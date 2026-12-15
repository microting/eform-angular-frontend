using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Hosting.CentralLogin;
using eFormAPI.Web.Hosting.Security;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.ExternalLinks;
using eFormAPI.Web.Integration.Tests.Identity;
using eFormAPI.Web.Services.CentralLogin;
using eFormCore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microting.eForm.Infrastructure;
using Microting.eForm.Infrastructure.Data.Entities;
using Microting.eForm.Infrastructure.Helpers;
using Microting.EformAngularFrontendBase.Infrastructure.Data;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services;

/// <summary>
/// Tenant → central sync (spec §13.5, §13.12) and central → tenant mirrors, over the REAL
/// Identity store with the production wiring: a pooled BaseDbContext whose options carry the
/// singleton <see cref="CentralUserSyncInterceptor"/>, so every UserManager write path is
/// observed exactly as in the host, and the interceptor's fresh scopes get their own context.
/// Only my.microting.com (<see cref="ICentralIdentityClient"/>) is substituted.
///
/// Fixture hygiene as in IdentityTestHost: GUID-unique addresses, teardown deletes the users
/// this fixture created (UserLogins cascade).
/// </summary>
[TestFixture]
public class CentralUserSyncTests : DbTestFixture
{
    private const string FirstPhrase = "Correct-horse-1";
    private const string SecondPhrase = "Other-horse-2";

    private ServiceProvider _provider;
    private IServiceScope _scope;
    private ICentralIdentityClient _client;
    private IdentityModeOptions _mode;
    private IOptionsMonitor<IdentityModeOptions> _monitor;
    private readonly List<int> _created = new();
    private IEFormCoreService _coreHelper;
    private WorkerSyncWithoutBackend _workerSync;
    private RecordingLogger<PhoneOnlyWorkerSync> _workerLog;

    /// <summary>The SDK database the phone-only worker follow-up (#8274) writes to; one per fixture run.</summary>
    private static readonly string SdkConnectionString =
        ShiftedLookupIdsSdkDatabase.ConnectionStringFor("eform-8274-mirror-worker-tests");

    [OneTimeSetUp]
    public async Task CreateSdkDatabase()
    {
        await using var db = ShiftedLookupIdsSdkDatabase.Open(SdkConnectionString);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public async Task DropSdkDatabase()
    {
        await using var db = ShiftedLookupIdsSdkDatabase.Open(SdkConnectionString);
        await db.Database.EnsureDeletedAsync();
    }

    [SetUp]
    public void BuildHost()
    {
        _created.Clear();
        _client = Substitute.For<ICentralIdentityClient>();
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.Accepted);
        CentralCreates(null); // my.microting.com makes no account unless a test says so
        _mode = new IdentityModeOptions();
        var monitor = Substitute.For<IOptionsMonitor<IdentityModeOptions>>();
        monitor.CurrentValue.Returns(_ => _mode);
        _monitor = monitor;

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["EformTokenOptions:Issuer"] = "central-sync-tests",
                ["EformTokenOptions:SigningKey"] = "central-sync-tests-signing-key-long-enough-for-hmac-sha256"
            })
            .Build();
        var serverVersion = new MariaDbServerVersion(ServerVersion.AutoDetect(ConnectionString));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpContextAccessor();
        services.AddSingleton(monitor);
        services.AddSingleton(_client);
        // The production registration shape (Startup): pooled, interceptor from the root provider.
        services.AddSingleton<CentralUserSyncInterceptor>();
        services.AddDbContextPool<BaseDbContext>((sp, o) => o
            .UseMySql(ConnectionString, serverVersion, b => b.EnableRetryOnFailure())
            .WithCentralSync(sp));
        services.AddIdentity<EformUser, EformRole>()
            .AddEntityFrameworkStores<BaseDbContext>()
            .AddDefaultTokenProviders();
        services.AddEFormAuth(configuration, new List<PluginPermissionModel>());
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddScoped<ICentralMirrorService, CentralMirrorService>();
        // The real worker follow-up over a real SDK database; only the Microting backend push is recorded.
        _coreHelper = Substitute.For<IEFormCoreService>();
        _coreHelper.GetCore().Returns(_ => new Core { DbContextHelper = new DbContextHelper(SdkConnectionString) });
        services.AddSingleton(_coreHelper);
        _workerLog = new RecordingLogger<PhoneOnlyWorkerSync>();
        services.AddScoped<IPhoneOnlyWorkerSync>(_ =>
            _workerSync = new WorkerSyncWithoutBackend(_coreHelper, _workerLog));

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    [TearDown]
    public async Task DisposeHost()
    {
        _scope.Dispose();
        await using (var scope = _provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
            await db.Users.Where(u => _created.Contains(u.Id)).ExecuteDeleteAsync();
        }

        await _provider.DisposeAsync();
    }

    private UserManager<EformUser> UserManager => _scope.ServiceProvider.GetRequiredService<UserManager<EformUser>>();

    private ICentralMirrorService MirrorService => _scope.ServiceProvider.GetRequiredService<ICentralMirrorService>();

    private static EformUser NewUser(string email) => new()
    {
        UserName = email,
        Email = email,
        FirstName = "Jane",
        LastName = "Doe",
        Locale = "en",
        TimeZone = "Europe/Copenhagen",
        Formats = "de-DE",
        EmailConfirmed = true
    };

    private static string UniqueEmail() => $"jane.doe+{Guid.NewGuid():N}@example.org";

    private async Task<EformUser> CreateUserAsync(string phrase = FirstPhrase, string email = null)
    {
        var user = NewUser(email ?? UniqueEmail());
        var created = phrase == null
            ? await UserManager.CreateAsync(user)
            : await UserManager.CreateAsync(user, phrase);
        Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
        _created.Add(user.Id);
        return user;
    }

    /// <summary>Writes a UserLogins row in its own scope (the fixture side, not the code under test).</summary>
    private async Task AddLinkAsync(int userId, string provider, string key)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        db.Set<IdentityUserLogin<int>>().Add(new IdentityUserLogin<int>
        {
            LoginProvider = provider, ProviderKey = key, ProviderDisplayName = provider, UserId = userId
        });
        await db.SaveChangesAsync();
    }

    private async Task<(EformUser User, string AccountId)> CreateLinkedUserAsync()
    {
        _mode.Mode = "Local"; // no create-on-insert while the fixture builds the user
        var user = await CreateUserAsync();
        var accountId = $"central-{Guid.NewGuid():N}";
        await AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, accountId);
        return (user, accountId);
    }

    private async Task<(string Hash, string Stamp)> StoredAsync(int userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var row = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.PasswordHash, u.SecurityStamp }).SingleAsync();
        return (row.PasswordHash, row.SecurityStamp);
    }

    private async Task<List<IdentityUserLogin<int>>> StoredLinksAsync(int userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        return await db.Set<IdentityUserLogin<int>>().AsNoTracking().Where(l => l.UserId == userId).ToListAsync();
    }

    private void CentralCreates(string accountId)
        => _client.CreateAccountAsync(default, default)
            .ReturnsForAnyArgs(new CentralCreateAccountResult(accountId, true));

    /// <summary>Payloads the client received, in call order.</summary>
    private List<T> Received<T>(string method)
        => _client.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == method)
            .Select(c => (T)c.GetArguments()[0])
            .ToList();

    private List<CentralSyncPayload> Synced => Received<CentralSyncPayload>(nameof(ICentralIdentityClient.SyncAsync));

    private List<CentralCreateAccountPayload> CreateRequests
        => Received<CentralCreateAccountPayload>(nameof(ICentralIdentityClient.CreateAccountAsync));

    // ---------------- tenant → central sync ----------------

    [Test]
    public async Task PasswordChangeOnTenant_PushesNewHash()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var (oldHash, _) = await StoredAsync(user.Id);

        var result = await UserManager.ReplacePasswordAsync(user, SecondPhrase, NullLogger.Instance);
        Assert.That(result.Succeeded, Is.True);

        var (newHash, newStamp) = await StoredAsync(user.Id);
        Assert.That(Synced, Is.Not.Empty, "a password change of a linked user is pushed");
        var last = Synced.Last();
        Assert.That(last.TenantUserId, Is.EqualTo(user.Id));
        Assert.That(last.AccountId, Is.EqualTo(accountId));
        Assert.That(last.PasswordHash, Is.Not.EqualTo(oldHash).And.EqualTo(newHash));
        Assert.That(last.SecurityStamp, Is.EqualTo(newStamp));
        Assert.That(Synced.Select(p => p.PasswordHash), Has.None.EqualTo(SecondPhrase),
            "the hash is pushed, never the plaintext");
        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
    }

    [Test]
    public async Task WorkerEmailChange_PushesEmail()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Shadow";
        var newEmail = UniqueEmail();

        // BackendConfiguration's shape: plain UpdateAsync, no SetEmailAsync, stamp not rotated.
        user.Email = newEmail;
        user.UserName = newEmail;
        var result = await UserManager.UpdateAsync(user);
        Assert.That(result.Succeeded, Is.True);

        Assert.That(Synced, Has.Count.EqualTo(1));
        var pushed = Synced.Single();
        Assert.That(pushed.AccountId, Is.EqualTo(accountId));
        Assert.That(pushed.Email, Is.EqualTo(newEmail));
        Assert.That(pushed.UserName, Is.EqualTo(newEmail));
    }

    [Test]
    public async Task WorkerPhoneCleared_PushesEmptyPhone_SoTheCentralNumberIsCleared()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Shadow";
        user.PhoneNumber = "+4512345678";
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);
        Assert.That(Synced.Last().PhoneNumber, Is.EqualTo("+4512345678"));

        user.PhoneNumber = null;
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);

        var pushed = Synced.Last();
        Assert.That(pushed.AccountId, Is.EqualTo(accountId));
        // The portal reads null as "no change"; only "" clears the number.
        Assert.That(pushed.PhoneNumber, Is.EqualTo(""));
    }

    [Test]
    public async Task UnwatchedChange_NoPush()
    {
        var (user, _) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";

        // A login-counter write: UpdateAsync marks every column modified, but none of the
        // watched values changed.
        await UserManager.AccessFailedAsync(user);
        await UserManager.ResetAccessFailedCountAsync(user);

        Assert.That(Synced, Is.Empty);
    }

    [Test]
    public async Task LocalMode_NoPush()
    {
        var (user, _) = await CreateLinkedUserAsync();
        _mode.Mode = "Local";

        user.Email = UniqueEmail();
        await UserManager.UpdateAsync(user);
        await UserManager.ReplacePasswordAsync(user, SecondPhrase, NullLogger.Instance);

        await _client.DidNotReceiveWithAnyArgs().SyncAsync(default, default);
        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
    }

    [Test]
    public async Task UnlinkedUser_NoPush()
    {
        _mode.Mode = "Central";
        var user = await CreateUserAsync(); // central refuses the account (client returns null)

        user.Email = UniqueEmail();
        await UserManager.UpdateAsync(user);
        await UserManager.ReplacePasswordAsync(user, SecondPhrase, NullLogger.Instance);

        await _client.DidNotReceiveWithAnyArgs().SyncAsync(default, default);
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);
    }

    // ---------------- new users get a central account at once (§13.12) ----------------

    [Test]
    public async Task NewWorker_InCentralMode_GetsAccountAndLinkImmediately()
    {
        _mode.Mode = "Central";
        var accountId = $"central-{Guid.NewGuid():N}";
        CentralCreates(accountId);
        var email = UniqueEmail();

        // BackendConfiguration's CreateDeviceUser: the worker's email is set, no password.
        var user = await CreateUserAsync(phrase: null, email: email);
        var stampAfterCreate = user.SecurityStamp;

        var links = await StoredLinksAsync(user.Id);
        Assert.That(links.Select(l => (l.LoginProvider, l.ProviderKey)),
            Is.EqualTo(new[] { (ExternalLoginProviders.MyMicrotingCentral, accountId) }));
        var (hash, stamp) = await StoredAsync(user.Id);
        Assert.That(stamp, Is.EqualTo(stampAfterCreate), "adding the link does not rotate the stamp");

        var request = CreateRequests.Single();
        Assert.That(request.TenantUserId, Is.EqualTo(user.Id));
        Assert.That(request.Email, Is.EqualTo(email));
        Assert.That(request.UserName, Is.EqualTo(email));
        Assert.That(request.PasswordHash, Is.Null.And.EqualTo(hash));
        Assert.That(request.SecurityStamp, Is.EqualTo(stamp));
        Assert.That(request.EmailConfirmed, Is.True);

        // The link's own save is intercepted too: it must not echo a sync or a second create.
        Assert.That(Synced, Is.Empty);

        // BackendConfiguration carries on with the same tracked user (AddToRoleAsync): the
        // post-commit link write must not leave it with a stale concurrency stamp.
        await using (var roleScope = _provider.CreateAsyncScope())
        {
            var roles = roleScope.ServiceProvider.GetRequiredService<RoleManager<EformRole>>();
            if (!await roles.RoleExistsAsync(EformRole.User))
            {
                await roles.CreateAsync(new EformRole { Name = EformRole.User });
            }
        }

        var role = await UserManager.AddToRoleAsync(user, EformRole.User);
        Assert.That(role.Succeeded, Is.True, string.Join(" ", role.Errors.Select(e => e.Code)));
        Assert.That(CreateRequests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task NewWorker_InCentralMode_AccountRefused_RetriedOnNextChange()
    {
        _mode.Mode = "Central";
        var user = await CreateUserAsync(phrase: null); // client returns null: no account
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);

        var accountId = $"central-{Guid.NewGuid():N}";
        CentralCreates(accountId);
        user.PhoneNumber = "+4512345678";
        await UserManager.UpdateAsync(user);

        Assert.That((await StoredLinksAsync(user.Id)).Select(l => l.ProviderKey), Is.EqualTo(new[] { accountId }));
    }

    private EformUser NewAddedUser() => new()
    {
        UserName = UniqueEmail(), Email = UniqueEmail(), FirstName = "Jane", LastName = "Doe", Locale = "en",
        TimeZone = "Europe/Copenhagen", Formats = "de-DE", EmailConfirmed = true, IsActive = true,
        SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString("N"),
    };

    /// <summary>Two new users in ONE save, as one SaveChanges of a context that tracks both.</summary>
    private async Task<(EformUser First, EformUser Second)> AddTwoUsersInOneSaveAsync()
    {
        var db = _scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var first = NewAddedUser();
        var second = NewAddedUser();
        foreach (var u in new[] { first, second })
        {
            u.NormalizedUserName = u.UserName.ToUpperInvariant();
            u.NormalizedEmail = u.Email.ToUpperInvariant();
            db.Users.Add(u);
        }

        await db.SaveChangesAsync();
        _created.Add(first.Id);
        _created.Add(second.Id);
        return (first, second);
    }

    [Test]
    public async Task NewUsers_FirstAccountRefused_SecondStillGetsAccountAndLink()
    {
        _mode.Mode = "Central";
        var accountId = $"central-{Guid.NewGuid():N}";
        _client.CreateAccountAsync(default, default).ReturnsForAnyArgs(
            new CentralCreateAccountResult(null, true), // 409 duplicate_email for the first user
            new CentralCreateAccountResult(accountId, true));

        var (first, second) = await AddTwoUsersInOneSaveAsync();

        Assert.That(CreateRequests.Select(r => r.TenantUserId), Is.EqualTo(new[] { first.Id, second.Id }));
        Assert.That(await StoredLinksAsync(first.Id), Is.Empty);
        Assert.That((await StoredLinksAsync(second.Id)).Select(l => l.ProviderKey), Is.EqualTo(new[] { accountId }));
    }

    [Test]
    public async Task NewWorker_InLocalMode_NoAccount()
    {
        _mode.Mode = "Local";
        CentralCreates("central-never");

        var user = await CreateUserAsync(phrase: null);

        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);
    }

    [TestCase("@microting.invalid")]
    [TestCase("@invalid.invalid")]
    [TestCase("@delegated.invalid")]
    public async Task PlaceholderWorker_NoAccount(string domain)
    {
        _mode.Mode = "Central";
        CentralCreates("central-never");

        var user = await CreateUserAsync(phrase: null, email: $"worker-{Guid.NewGuid():N}{domain}");

        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task ServiceAccount_NoAccount()
    {
        var email = UniqueEmail();
        _mode.Mode = "Shadow";
        _mode.ServiceAccountUserName = email.ToUpperInvariant();
        CentralCreates("central-never");

        var user = await CreateUserAsync(email: email);

        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task StaffEmail_NoAccount()
    {
        _mode.Mode = "Central";
        CentralCreates("central-never");

        var user = await CreateUserAsync(phrase: null, email: $"staff-{Guid.NewGuid():N}@Microting.DK");

        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task UserId1_NoAccount()
    {
        _mode.Mode = "Central";
        CentralCreates("central-never");

        // Id 1 may already exist in the shared test schema; create it only when it does not.
        var first = await UserManager.FindByIdAsync("1");
        if (first == null)
        {
            first = NewUser(UniqueEmail());
            first.Id = 1;
            Assert.That((await UserManager.CreateAsync(first)).Succeeded, Is.True);
            _created.Add(1);
        }
        else
        {
            var original = first.FirstName;
            first.FirstName = original + "x";
            await UserManager.UpdateAsync(first);
            first.FirstName = original;
            await UserManager.UpdateAsync(first);
        }

        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
        Assert.That((await StoredLinksAsync(1)).Where(l => l.LoginProvider == ExternalLoginProviders.MyMicrotingCentral),
            Is.Empty);
    }

    [Test]
    public async Task ResignedWorker_InCentralMode_NoAccount()
    {
        _mode.Mode = "Central";
        CentralCreates("central-never");

        var user = NewUser(UniqueEmail());
        user.IsActive = false;
        Assert.That((await UserManager.CreateAsync(user)).Succeeded, Is.True);
        _created.Add(user.Id);
        user.FirstName = "Janine";
        await UserManager.UpdateAsync(user);

        await _client.DidNotReceiveWithAnyArgs().CreateAccountAsync(default, default);
        Assert.That(await StoredLinksAsync(user.Id), Is.Empty);
    }

    [Test]
    public async Task ReactivatedWorker_GetsAccount()
    {
        _mode.Mode = "Central";
        var user = NewUser(UniqueEmail());
        user.IsActive = false;
        Assert.That((await UserManager.CreateAsync(user)).Succeeded, Is.True);
        _created.Add(user.Id);

        var accountId = $"central-{Guid.NewGuid():N}";
        CentralCreates(accountId);
        user.IsActive = true; // BackendConfiguration's UpdateDeviceUser: IsActive = !Resigned, plain UpdateAsync
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);

        Assert.That((await StoredLinksAsync(user.Id)).Select(l => l.ProviderKey), Is.EqualTo(new[] { accountId }));
    }

    [Test]
    public async Task IsActiveChange_OfLinkedUser_NoPush()
    {
        var (user, _) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";

        user.IsActive = false;
        await UserManager.UpdateAsync(user);

        Assert.That(Synced, Is.Empty, "IsActive is watched for account creation only");
    }

    [Test]
    public async Task AuthenticatorFlagChange_PushesTwoFactorOn()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";

        user.IsGoogleAuthenticatorEnabled = true;
        await UserManager.UpdateAsync(user);

        var pushed = Synced.Single();
        Assert.That(pushed.AccountId, Is.EqualTo(accountId));
        Assert.That(pushed.TwoFactorEnabled, Is.True);
    }

    [Test]
    public async Task UnansweredCall_SkipsTheRestOfTheSave()
    {
        _mode.Mode = "Central";
        _client.CreateAccountAsync(default, default).ReturnsForAnyArgs(new CentralCreateAccountResult(null, false));
        var db = _scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var users = Enumerable.Range(0, 3).Select(_ => NewUser(UniqueEmail())).ToList();
        foreach (var u in users)
        {
            u.NormalizedEmail = u.Email.ToUpperInvariant();
            u.NormalizedUserName = u.UserName.ToUpperInvariant();
            u.SecurityStamp = Guid.NewGuid().ToString("N");
            db.Users.Add(u);
        }

        await db.SaveChangesAsync();
        _created.AddRange(users.Select(u => u.Id));

        Assert.That(CreateRequests, Has.Count.EqualTo(1), "one unanswered call, the other users are skipped");
    }

    // ---------------- phone-only users ----------------

    private static string UniquePhone() => $"+45{Random.Shared.Next(20000000, 99999999)}";

    private async Task<EformUser> CreatePhoneOnlyUserAsync(string e164)
    {
        var user = NewUser(PhoneOnlyLogin.SyntheticEmail(e164));
        user.UserName = e164;
        user.PhoneNumber = e164;
        var created = await UserManager.CreateAsync(user);
        Assert.That(created.Succeeded, Is.True, string.Join(" ", created.Errors.Select(e => e.Description)));
        _created.Add(user.Id);
        return user;
    }

    private async Task<(string UserName, string Email, string Phone)> LoginAsync(int userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<BaseDbContext>().Users.AsNoTracking()
            .Where(u => u.Id == userId).Select(u => new { u.UserName, u.Email, u.PhoneNumber }).SingleAsync();
        return (row.UserName, row.Email, row.PhoneNumber);
    }

    [Test]
    public async Task PhoneOnlyUser_IsEligible_CreatePayloadEmailNull_PhoneE164()
    {
        _mode.Mode = "Central";
        CentralCreates($"central-{Guid.NewGuid():N}");
        var phone = UniquePhone();

        var user = await CreatePhoneOnlyUserAsync(phone);

        var request = CreateRequests.Single();
        Assert.That(request.TenantUserId, Is.EqualTo(user.Id));
        Assert.That(request.Email, Is.Null, "the synthetic address never leaves the tenant");
        Assert.That(request.PhoneNumber, Is.EqualTo(phone));
        Assert.That(request.UserName, Is.EqualTo(phone));
        Assert.That((await StoredLinksAsync(user.Id)).Count, Is.EqualTo(1));
    }

    [Test]
    public async Task PhoneOnlyUser_SyncPayload_EmailEmptyString()
    {
        _mode.Mode = "Local";
        var user = await CreatePhoneOnlyUserAsync(UniquePhone());
        await AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, "central-phone-only");
        _mode.Mode = "Shadow";
        user.FirstName = "Janet";
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);

        Assert.That(Synced.Single().Email, Is.EqualTo(""), "an empty string clears a former address centrally");
    }

    [Test]
    public async Task NormalUser_Payloads_Unchanged()
    {
        _mode.Mode = "Central";
        CentralCreates($"central-{Guid.NewGuid():N}");
        var email = UniqueEmail();
        var user = await CreateUserAsync(phrase: null, email: email);
        Assert.That(CreateRequests.Single().Email, Is.EqualTo(email));

        user.FirstName = "Janet";
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);
        Assert.That(Synced.Single().Email, Is.EqualTo(email));
    }

    private async Task<(EformUser User, string AccountId)> CreateLinkedPhoneOnlyAsync(string e164)
    {
        _mode.Mode = "Local";
        var user = await CreatePhoneOnlyUserAsync(e164);
        var accountId = $"central-{Guid.NewGuid():N}";
        await AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingCentral, accountId);
        _mode.Mode = "Central";
        return (user, accountId);
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_RenamesLogin()
    {
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(UniquePhone());
        var newPhone = UniquePhone();
        var payload = Mirror(user.Id, accountId);
        payload.PhoneNumber = newPhone;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var stored = await LoginAsync(user.Id);
        Assert.That(stored.UserName, Is.EqualTo(newPhone));
        Assert.That(stored.Email, Is.EqualTo(PhoneOnlyLogin.SyntheticEmail(newPhone)));
        Assert.That(stored.Phone, Is.EqualTo(newPhone));
        Assert.That(await UserManager.FindByNameAsync(newPhone), Is.Not.Null);
        Assert.That(Synced, Is.Empty);
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_PhoneCleared_KeepsLogin()
    {
        // Ruling: a phone-only user has no other login, so a cleared portal phone keeps the old number.
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var payload = Mirror(user.Id, accountId);
        payload.PhoneNumber = "";

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var stored = await LoginAsync(user.Id);
        Assert.That(stored.UserName, Is.EqualTo(phone));
        Assert.That(stored.Email, Is.EqualTo(PhoneOnlyLogin.SyntheticEmail(phone)));
        Assert.That(stored.Phone, Is.Empty, "the phone itself is cleared");
        Assert.That(await UserManager.FindByNameAsync(phone), Is.Not.Null, "the old number still logs in");
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_NumberHeldByOther_KeepsLogin()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var heldPhone = UniquePhone();
        _mode.Mode = "Local";
        await CreatePhoneOnlyUserAsync(heldPhone);
        _mode.Mode = "Central";
        var payload = Mirror(user.Id, accountId);
        payload.PhoneNumber = heldPhone;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Message, Is.EqualTo(CentralMirrorService.UserNameKeptMessage));
        var stored = await LoginAsync(user.Id);
        Assert.That(stored.UserName, Is.EqualTo(phone), "the login stays on the old number");
        Assert.That(stored.Email, Is.EqualTo(PhoneOnlyLogin.SyntheticEmail(phone)),
            "the synthetic address goes with the login, so it stays too");
        Assert.That(stored.Phone, Is.EqualTo(heldPhone), "the phone is applied");
    }

    [Test]
    public async Task MirrorPhone_NormalUser_KeepsUserName()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var before = await LoginAsync(user.Id);
        var newPhone = UniquePhone();
        var payload = Mirror(user.Id, accountId);
        payload.PhoneNumber = newPhone;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var stored = await LoginAsync(user.Id);
        Assert.That(stored.UserName, Is.EqualTo(before.UserName));
        Assert.That(stored.Email, Is.EqualTo(before.Email));
        Assert.That(stored.Phone, Is.EqualTo(newPhone));
    }

    [Test]
    public async Task MirrorEmail_PhoneOnlyUser_MovesToEmailShape()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var address = UniqueEmail();
        var payload = Mirror(user.Id, accountId);
        payload.Email = address;
        payload.UserName = address;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var stored = await LoginAsync(user.Id);
        Assert.That(stored.UserName, Is.EqualTo(address));
        Assert.That(stored.Email, Is.EqualTo(address));
        Assert.That(stored.Phone, Is.EqualTo(phone), "the phone is kept");
        Assert.That(await UserManager.FindByNameAsync(phone), Is.Null);
    }

    // ---------------- phone-only users: the SDK worker follows the mirrored login (#8274) ----------------

    /// <summary>Pushes nothing to the Microting backend (there is none in a test); records which workers it would push.</summary>
    private sealed class WorkerSyncWithoutBackend(IEFormCoreService coreHelper, ILogger<PhoneOnlyWorkerSync> logger)
        : PhoneOnlyWorkerSync(coreHelper, logger)
    {
        public List<int> Pushed { get; } = new();

        /// <summary>False: the backend refuses the push, as Advanced_WorkerUpdate does when the communicator fails.</summary>
        public bool BackendAccepts { get; set; } = true;

        protected override Task<bool> PushToBackendAsync(Worker worker)
        {
            Pushed.Add(worker.MicrotingUid);
            return Task.FromResult(BackendAccepts);
        }
    }

    /// <summary>The way a worker's phone is typed in Medarbejdere: national digits, spaced ("20 00 00 01").</summary>
    private static string Typed(string e164) => string.Join(" ", Enumerable.Range(0, 4).Select(i => e164.Substring(3 + 2 * i, 2)));

    private static async Task<Worker> CreateWorkerAsync(string phone, string email = null, bool removed = false)
    {
        await using var db = ShiftedLookupIdsSdkDatabase.Open(SdkConnectionString);
        var worker = new Worker
        {
            FirstName = "Jane", LastName = "Doe", PhoneNumber = phone, Email = email,
            MicrotingUid = Random.Shared.Next(1_000_000, int.MaxValue)
        };
        await worker.Create(db);
        if (removed)
        {
            await worker.Delete(db);
        }

        return worker;
    }

    private static async Task<Worker> StoredWorkerAsync(int id)
    {
        await using var db = ShiftedLookupIdsSdkDatabase.Open(SdkConnectionString);
        return await db.Workers.AsNoTracking().SingleAsync(w => w.Id == id);
    }

    private async Task<CentralMirrorPayload> MirrorNewPhoneAsync(EformUser user, string accountId, string phone)
    {
        var payload = Mirror(user.Id, accountId);
        payload.PhoneNumber = phone;
        var result = await MirrorService.ApplyMirrorAsync(payload);
        Assert.That(result.Success, Is.True, result.Message);
        return payload;
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_LegacyWorkerWithoutEmail_MatchedByPhone_UpdatesPhone()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(Typed(phone));
        var newPhone = UniquePhone();

        await MirrorNewPhoneAsync(user, accountId, newPhone);

        var stored = await StoredWorkerAsync(worker.Id);
        Assert.That(stored.PhoneNumber, Is.EqualTo(newPhone));
        Assert.That(stored.Email, Is.Null, "a legacy worker is not given a synthetic address");
        Assert.That(_workerSync.Pushed, Is.Empty, "a phone is not part of the backend worker record");
    }

    [Test]
    public async Task MirrorEmail_PhoneOnlyUser_SetsWorkerEmail_KeepsPhone()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(phone);
        var address = UniqueEmail();
        var payload = Mirror(user.Id, accountId);
        payload.Email = address;
        payload.UserName = address;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var stored = await StoredWorkerAsync(worker.Id);
        Assert.That(stored.Email, Is.EqualTo(address));
        Assert.That(stored.PhoneNumber, Is.EqualTo(phone), "the phone is kept");
        Assert.That(_workerSync.Pushed, Is.EqualTo(new[] { worker.MicrotingUid }),
            "the address goes to the Microting backend too, so the devices get it");
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_WorkerOnOldSynthetic_FollowsToNewSyntheticAndPhone()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(Typed(phone), PhoneOnlyLogin.SyntheticEmail(phone));
        var newPhone = UniquePhone();

        await MirrorNewPhoneAsync(user, accountId, newPhone);

        var stored = await StoredWorkerAsync(worker.Id);
        Assert.That(stored.PhoneNumber, Is.EqualTo(newPhone));
        Assert.That(stored.Email, Is.EqualTo(PhoneOnlyLogin.SyntheticEmail(newPhone)),
            "the worker stays on the login's address, so Worker.Email == user.Email joins still resolve it");
        Assert.That(stored.Email, Is.EqualTo((await LoginAsync(user.Id)).Email));
        Assert.That(_workerSync.Pushed, Is.EqualTo(new[] { worker.MicrotingUid }), "the changed address is pushed");
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_SyntheticFollow_BackendRefuses_LocalKept_MirrorApplied()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(phone, PhoneOnlyLogin.SyntheticEmail(phone));
        var newPhone = UniquePhone();
        // The scope's instance, the one the mirror service gets.
        ((WorkerSyncWithoutBackend)_scope.ServiceProvider.GetRequiredService<IPhoneOnlyWorkerSync>()).BackendAccepts = false;

        await MirrorNewPhoneAsync(user, accountId, newPhone);

        var stored = await StoredWorkerAsync(worker.Id);
        Assert.That(stored.PhoneNumber, Is.EqualTo(newPhone), "the local worker is updated regardless");
        Assert.That(stored.Email, Is.EqualTo(PhoneOnlyLogin.SyntheticEmail(newPhone)));
        Assert.That(_workerSync.Pushed, Is.EqualTo(new[] { worker.MicrotingUid }));
        Assert.That(_workerLog.At(LogLevel.Warning), Has.Some.Contains("the Microting backend did not"));
        Assert.That((await LoginAsync(user.Id)).UserName, Is.EqualTo(newPhone), "the mirror itself is applied");
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_TwoWorkersOnOldSynthetic_ChangesNone()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var synthetic = PhoneOnlyLogin.SyntheticEmail(phone);
        var first = await CreateWorkerAsync(phone, synthetic);
        var second = await CreateWorkerAsync(phone, synthetic);

        await MirrorNewPhoneAsync(user, accountId, UniquePhone());

        foreach (var id in new[] { first.Id, second.Id })
        {
            var stored = await StoredWorkerAsync(id);
            Assert.That(stored.PhoneNumber, Is.EqualTo(phone));
            Assert.That(stored.Email, Is.EqualTo(synthetic));
        }

        Assert.That(_workerSync.Pushed, Is.Empty);
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_SyntheticMatchWins_OverLegacyPhoneMatch()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var onSynthetic = await CreateWorkerAsync(phone, PhoneOnlyLogin.SyntheticEmail(phone));
        var legacy = await CreateWorkerAsync(phone);
        var newPhone = UniquePhone();

        await MirrorNewPhoneAsync(user, accountId, newPhone);

        Assert.That((await StoredWorkerAsync(onSynthetic.Id)).PhoneNumber, Is.EqualTo(newPhone));
        Assert.That((await StoredWorkerAsync(legacy.Id)).PhoneNumber, Is.EqualTo(phone));
    }

    [Test]
    public async Task MirrorEmail_PhoneOnlyUser_ReplacesWorkerSynthetic_KeepsPhone()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(phone, PhoneOnlyLogin.SyntheticEmail(phone));
        var address = UniqueEmail();
        var payload = Mirror(user.Id, accountId);
        payload.Email = address;
        payload.UserName = address;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var stored = await StoredWorkerAsync(worker.Id);
        Assert.That(stored.Email, Is.EqualTo(address));
        Assert.That(stored.PhoneNumber, Is.EqualTo(phone));
        Assert.That(_workerSync.Pushed, Is.EqualTo(new[] { worker.MicrotingUid }));
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_TwoWorkersWithOldNumber_ChangesNone()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var first = await CreateWorkerAsync(phone);
        var second = await CreateWorkerAsync(Typed(phone));

        await MirrorNewPhoneAsync(user, accountId, UniquePhone());

        Assert.That((await StoredWorkerAsync(first.Id)).PhoneNumber, Is.EqualTo(phone));
        Assert.That((await StoredWorkerAsync(second.Id)).PhoneNumber, Is.EqualTo(Typed(phone)));
        Assert.That((await LoginAsync(user.Id)).UserName, Is.Not.EqualTo(phone), "the login itself still follows");
    }

    [Test]
    public async Task MirrorPhone_PhoneOnlyUser_OnlyTheLiveWorkerWithoutEmailFollows()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var withEmail = await CreateWorkerAsync(phone, UniqueEmail());
        var removed = await CreateWorkerAsync(phone, removed: true);
        var live = await CreateWorkerAsync(phone);
        var newPhone = UniquePhone();

        await MirrorNewPhoneAsync(user, accountId, newPhone);

        Assert.That((await StoredWorkerAsync(live.Id)).PhoneNumber, Is.EqualTo(newPhone));
        Assert.That((await StoredWorkerAsync(withEmail.Id)).PhoneNumber, Is.EqualTo(phone));
        Assert.That((await StoredWorkerAsync(removed.Id)).PhoneNumber, Is.EqualTo(phone));
    }

    [Test]
    public async Task MirrorPhone_NormalUser_WorkerUntouched()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        var phone = UniquePhone();
        user.PhoneNumber = phone;
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);
        _mode.Mode = "Central";
        var worker = await CreateWorkerAsync(phone);

        await MirrorNewPhoneAsync(user, accountId, UniquePhone());

        Assert.That((await StoredWorkerAsync(worker.Id)).PhoneNumber, Is.EqualTo(phone));
        await _coreHelper.DidNotReceive().GetCore();
    }

    [Test]
    public async Task MirrorPhone_PhoneCleared_WorkerUntouched()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(phone);

        await MirrorNewPhoneAsync(user, accountId, "");

        Assert.That((await StoredWorkerAsync(worker.Id)).PhoneNumber, Is.EqualTo(phone));
        await _coreHelper.DidNotReceive().GetCore();
    }

    [Test]
    public async Task MirrorPhone_SameNumberOtherFormat_WorkerUntouched()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var worker = await CreateWorkerAsync(Typed(phone));

        await MirrorNewPhoneAsync(user, accountId, Typed(phone));

        Assert.That((await StoredWorkerAsync(worker.Id)).PhoneNumber, Is.EqualTo(Typed(phone)));
        await _coreHelper.DidNotReceive().GetCore();
    }

    [Test]
    public async Task MirrorPhone_NumberHeldByOther_WorkerUntouched()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        var heldPhone = UniquePhone();
        _mode.Mode = "Local";
        await CreatePhoneOnlyUserAsync(heldPhone);
        _mode.Mode = "Central";
        var worker = await CreateWorkerAsync(phone);

        await MirrorNewPhoneAsync(user, accountId, heldPhone);

        Assert.That((await StoredWorkerAsync(worker.Id)).PhoneNumber, Is.EqualTo(phone),
            "the login stayed on the old number, so the worker does too");
    }

    [Test]
    public async Task MirrorPhone_WorkerStoreFails_MirrorStillApplied()
    {
        var phone = UniquePhone();
        var (user, accountId) = await CreateLinkedPhoneOnlyAsync(phone);
        _coreHelper.GetCore().Returns<Core>(_ => throw new InvalidOperationException("SDK unavailable"));
        var newPhone = UniquePhone();

        await MirrorNewPhoneAsync(user, accountId, newPhone);

        Assert.That((await LoginAsync(user.Id)).UserName, Is.EqualTo(newPhone));
    }

    // ---------------- central → tenant mirror ----------------

    private static CentralMirrorPayload Mirror(int userId, string accountId) => new()
    {
        TenantUserId = userId,
        AccountId = accountId,
        PasswordHash = "AQAAAAIAAYagAAAAEMirroredHashValueForTestsOnly==",
        SecurityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant()
    };

    [Test]
    public async Task Mirror_SetsHashAndStamp_AndDoesNotEcho()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var payload = Mirror(user.Id, accountId);
        payload.FirstName = "Janet";

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        var (hash, stamp) = await StoredAsync(user.Id);
        Assert.That(hash, Is.EqualTo(payload.PasswordHash), "stored as given, not rehashed");
        Assert.That(stamp, Is.EqualTo(payload.SecurityStamp));
        Assert.That(Synced, Is.Empty, "a mirror from central is not pushed back to central");
    }

    [Test]
    public async Task Mirror_UserId1_Refused()
    {
        _mode.Mode = "Central";
        var before = await TryStoredAsync(1);

        var result = await MirrorService.ApplyMirrorAsync(Mirror(1, "central-any"));

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo(CentralMirrorService.RefusedMessage));
        Assert.That(await TryStoredAsync(1), Is.EqualTo(before));
    }

    [Test]
    public async Task Mirror_DelegatedPrincipal_Refused()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        await AddLinkAsync(user.Id, ExternalLoginProviders.MyMicrotingDelegated, $"advisor-{Guid.NewGuid():N}");
        _mode.Mode = "Central";
        var before = await StoredAsync(user.Id);

        var result = await MirrorService.ApplyMirrorAsync(Mirror(user.Id, accountId));

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo(CentralMirrorService.RefusedMessage));
        Assert.That(await StoredAsync(user.Id), Is.EqualTo(before));
    }

    [Test]
    public async Task Mirror_WrongAccountId_Refused()
    {
        var (user, _) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var before = await StoredAsync(user.Id);

        var result = await MirrorService.ApplyMirrorAsync(Mirror(user.Id, $"central-{Guid.NewGuid():N}"));

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo(CentralMirrorService.RefusedMessage));
        Assert.That(await StoredAsync(user.Id), Is.EqualTo(before));
    }

    [Test]
    public async Task Mirror_UnlinkedUser_Refused()
    {
        _mode.Mode = "Local";
        var user = await CreateUserAsync();
        var before = await StoredAsync(user.Id);

        var result = await MirrorService.ApplyMirrorAsync(Mirror(user.Id, $"central-{Guid.NewGuid():N}"));

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo(CentralMirrorService.RefusedMessage));
        Assert.That(await StoredAsync(user.Id), Is.EqualTo(before));
    }

    [Test]
    public async Task Mirror_UserName_IsApplied_AndNormalized()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var newName = UniqueEmail();
        var payload = Mirror(user.Id, accountId);
        payload.Email = newName;
        payload.UserName = newName;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        await using var scope = _provider.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<BaseDbContext>().Users.AsNoTracking()
            .Where(u => u.Id == user.Id)
            .Select(u => new { u.UserName, u.NormalizedUserName }).SingleAsync();
        Assert.That(stored.UserName, Is.EqualTo(newName));
        Assert.That(stored.NormalizedUserName, Is.EqualTo(newName.ToUpperInvariant()));
        Assert.That(await UserManager.FindByNameAsync(newName), Is.Not.Null);
        Assert.That(Synced, Is.Empty, "a mirror from central is not pushed back to central");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Mirror_UserNameTakenByAnotherUser_KeepsUserName_AppliesTheRest(bool differentCase)
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        var other = await CreateUserAsync();
        _mode.Mode = "Central";
        var oldName = (await UserManager.FindByIdAsync(user.Id.ToString())).UserName;
        var before = await StoredAsync(user.Id);
        var payload = Mirror(user.Id, accountId);
        payload.UserName = differentCase ? other.UserName.ToUpperInvariant() : other.UserName;
        payload.FirstName = "Janet";
        var log = new RecordingLogger<CentralMirrorService>();
        var service = new CentralMirrorService(UserManager,
            _scope.ServiceProvider.GetRequiredService<BaseDbContext>(), _client,
            _scope.ServiceProvider.GetRequiredService<IPhoneOnlyWorkerSync>(), log);

        var result = await service.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Message, Is.EqualTo(CentralMirrorService.UserNameKeptMessage));
        await using var scope = _provider.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<BaseDbContext>().Users.AsNoTracking()
            .Where(u => u.Id == user.Id)
            .Select(u => new { u.UserName, u.FirstName, u.PasswordHash, u.SecurityStamp }).SingleAsync();
        Assert.That(stored.UserName, Is.EqualTo(oldName), "the clashing user name is not applied");
        Assert.That(stored.FirstName, Is.EqualTo("Janet"), "everything else is");
        Assert.That(stored.PasswordHash, Is.EqualTo(payload.PasswordHash).And.Not.EqualTo(before.Hash));
        Assert.That(stored.SecurityStamp, Is.EqualTo(payload.SecurityStamp));
        Assert.That(Synced, Is.Empty, "a mirror from central is not pushed back to central");
        var warning = log.At(LogLevel.Warning).Single();
        Assert.That(warning, Does.Contain(user.Id.ToString()).And.Contain(other.Id.ToString()));
        Assert.That(warning, Does.Not.Contain(other.UserName), "no user name in the log");
    }

    [Test]
    public async Task Mirror_UserNameFree_ReturnsPlainSuccess()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var payload = Mirror(user.Id, accountId);
        payload.UserName = UniqueEmail();

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Message, Is.Not.EqualTo(CentralMirrorService.UserNameKeptMessage));
    }

    [Test]
    public async Task Mirror_WithoutUserName_LeavesUserNameUnchanged()
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        var originalName = user.UserName;
        var payload = Mirror(user.Id, accountId);
        payload.Email = UniqueEmail();

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        await using var scope = _provider.CreateAsyncScope();
        var name = await scope.ServiceProvider.GetRequiredService<BaseDbContext>().Users.AsNoTracking()
            .Where(u => u.Id == user.Id).Select(u => u.UserName).SingleAsync();
        Assert.That(name, Is.EqualTo(originalName));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Mirror_TwoFactor_SetsBothFlags(bool on)
    {
        var (user, accountId) = await CreateLinkedUserAsync();
        user.TwoFactorEnabled = !on;
        user.IsGoogleAuthenticatorEnabled = !on;
        Assert.That((await UserManager.UpdateAsync(user)).Succeeded, Is.True);
        _mode.Mode = "Central";
        var payload = Mirror(user.Id, accountId);
        payload.TwoFactorEnabled = on;

        var result = await MirrorService.ApplyMirrorAsync(payload);

        Assert.That(result.Success, Is.True, result.Message);
        await using var scope = _provider.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<BaseDbContext>().Users.AsNoTracking()
            .Where(u => u.Id == user.Id)
            .Select(u => new { u.TwoFactorEnabled, u.IsGoogleAuthenticatorEnabled }).SingleAsync();
        Assert.That(stored.TwoFactorEnabled, Is.EqualTo(on));
        Assert.That(stored.IsGoogleAuthenticatorEnabled, Is.EqualTo(on),
            "both flags, or the next sync would push the other one back");
    }

    [Test]
    public async Task Status_AsksOnlyForRequestedLinkedUsers()
    {
        var (first, _) = await CreateLinkedUserAsync();
        var (second, _) = await CreateLinkedUserAsync();
        var unlinked = await CreateUserAsync();
        _client.StatusAsync(default, default).ReturnsForAnyArgs(new List<CentralStatusItem>());

        var result = await MirrorService.GetStatusAsync(new[] { first.Id, unlinked.Id }, CancellationToken.None);

        Assert.That(result.Success, Is.True);
        await _client.Received(1).StatusAsync(Arg.Is<int[]>(ids => ids.SequenceEqual(new[] { first.Id })),
            Arg.Any<CancellationToken>());
        Assert.That(second.Id, Is.Not.EqualTo(first.Id));
    }

    // ---------------- reconcile ----------------

    private CentralReconcileService Reconcile(ILogger<CentralReconcileService> logger = null)
        => new(_provider.GetRequiredService<IServiceScopeFactory>(), _monitor,
            logger ?? NullLogger<CentralReconcileService>.Instance);

    [Test]
    public async Task Reconcile_LocalMode_NoCalls()
    {
        await CreateLinkedUserAsync();
        _mode.Mode = "Local";

        await Reconcile().RunOnceAsync(CancellationToken.None);

        Assert.That(_client.ReceivedCalls(), Is.Empty);
    }

    [TestCase("Shadow")]
    [TestCase("Central")]
    public async Task Reconcile_PushesEveryLinkedUserOnce(string mode)
    {
        var linked = new List<(EformUser User, string AccountId)>();
        for (var i = 0; i < 3; i++)
        {
            linked.Add(await CreateLinkedUserAsync());
        }

        var unlinked = await CreateUserAsync();
        _mode.Mode = mode;

        await Reconcile().RunOnceAsync(CancellationToken.None);

        var ours = Synced.Where(p => _created.Contains(p.TenantUserId)).ToList();
        Assert.That(ours.Select(p => p.TenantUserId), Is.EquivalentTo(linked.Select(l => l.User.Id)),
            "one push per linked user, none for the unlinked one");
        Assert.That(ours.Select(p => p.TenantUserId), Does.Not.Contain(unlinked.Id));
        foreach (var (user, accountId) in linked)
        {
            var pushed = ours.Single(p => p.TenantUserId == user.Id);
            Assert.That(pushed.AccountId, Is.EqualTo(accountId));
            Assert.That(pushed.PasswordHash, Is.EqualTo((await StoredAsync(user.Id)).Hash), "the hash, never a password");
        }
    }

    [TestCase(0d, 30)]
    [TestCase(0.5d, 30 + 150)]
    [TestCase(1d, 30 + 300)]
    public void Reconcile_StartDelay_IsStartupDelayPlusJitter(double fraction, int expectedSeconds)
        => Assert.That(CentralReconcileService.StartDelay(() => fraction),
            Is.EqualTo(TimeSpan.FromSeconds(expectedSeconds)));

    [Test]
    public void Reconcile_StartDelay_DefaultSourceStaysInRange()
    {
        var delay = CentralReconcileService.StartDelay(new CentralReconcileService(
            _provider.GetRequiredService<IServiceScopeFactory>(), _monitor,
            NullLogger<CentralReconcileService>.Instance).RandomFraction);
        Assert.That(delay, Is.InRange(CentralReconcileService.StartupDelay,
            CentralReconcileService.StartupDelay + CentralReconcileService.StartupJitter));
    }

    [Test]
    public async Task Reconcile_CancelledDuringRun_LogsNoWarning()
    {
        for (var i = 0; i < 2; i++)
        {
            await CreateLinkedUserAsync();
        }

        _mode.Mode = "Central";
        using var cts = new CancellationTokenSource();
        // Shutdown: the client sees the cancelled token and answers Unreachable.
        _client.SyncAsync(default, default).ReturnsForAnyArgs(_ =>
        {
            cts.Cancel();
            return CentralSyncOutcome.Unreachable;
        });
        var log = new RecordingLogger<CentralReconcileService>();

        Assert.That(() => Reconcile(log).RunOnceAsync(cts.Token), Throws.InstanceOf<OperationCanceledException>());

        Assert.That(log.At(LogLevel.Warning), Is.Empty);
    }

    [Test]
    public async Task Reconcile_Unreachable_StopsTheRun()
    {
        for (var i = 0; i < 3; i++)
        {
            await CreateLinkedUserAsync();
        }

        _mode.Mode = "Central";
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.Unreachable);
        var log = new RecordingLogger<CentralReconcileService>();

        await Reconcile(log).RunOnceAsync(CancellationToken.None);

        Assert.That(Synced, Has.Count.EqualTo(1), "the first unanswered push ends the run");
        Assert.That(log.At(LogLevel.Warning).Single(), Does.Contain("linked users skipped"));
    }

    [Test]
    public async Task Reconcile_NotAccepted_IsLogged_AndTheRunGoesOn()
    {
        var (first, _) = await CreateLinkedUserAsync();
        var (second, _) = await CreateLinkedUserAsync();
        _mode.Mode = "Central";
        _client.SyncAsync(default, default).ReturnsForAnyArgs(CentralSyncOutcome.NotAccepted);
        var log = new RecordingLogger<CentralReconcileService>();

        await Reconcile(log).RunOnceAsync(CancellationToken.None);

        Assert.That(Synced.Select(p => p.TenantUserId), Does.Contain(first.Id).And.Contain(second.Id));
        Assert.That(log.At(LogLevel.Warning), Does.Contain($"Central resync not accepted for user {first.Id}: NotAccepted")
            .And.Contain($"Central resync not accepted for user {second.Id}: NotAccepted"));
    }

    private async Task<(string Hash, string Stamp)?> TryStoredAsync(int userId)
    {
        await using var scope = _provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BaseDbContext>();
        var row = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.PasswordHash, u.SecurityStamp }).SingleOrDefaultAsync();
        return row == null ? null : (row.PasswordHash, row.SecurityStamp);
    }
}
