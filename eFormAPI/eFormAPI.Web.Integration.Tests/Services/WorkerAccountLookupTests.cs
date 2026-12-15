using System;
using System.Threading.Tasks;
using eFormAPI.Web.Services;
using eFormCore;
using Microsoft.EntityFrameworkCore;
using Microting.eForm.Infrastructure.Data.Entities;
using Microting.eForm.Infrastructure.Helpers;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services;

/// <summary>
/// WorkerAccountLookup over a real SDK database (#8274). A phone-only worker stores its login's synthetic
/// address on Worker.Email; a legacy one has no e-mail and is matched by its phone.
/// </summary>
[TestFixture]
public class WorkerAccountLookupTests
{
    private static readonly string SdkConnectionString =
        ShiftedLookupIdsSdkDatabase.ConnectionStringFor("eform-8274-worker-lookup-tests");

    private WorkerAccountLookup _lookup;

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
    public void Setup()
    {
        var coreHelper = Substitute.For<IEFormCoreService>();
        coreHelper.GetCore().Returns(_ => new Core { DbContextHelper = new DbContextHelper(SdkConnectionString) });
        _lookup = new WorkerAccountLookup(coreHelper);
    }

    private static string UniquePhone() => $"+45{Random.Shared.Next(20000000, 99999999)}";

    private static async Task CreateWorkerAsync(string phone, string email, bool removed = false)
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
    }

    [Test]
    public async Task SyntheticStoredOnLiveWorker_IsLiveWorker()
    {
        var phone = UniquePhone();
        var synthetic = PhoneOnlyLogin.SyntheticEmail(phone);
        await CreateWorkerAsync(phone, synthetic);

        Assert.That(await _lookup.IsLiveWorkerAsync(synthetic), Is.True);
    }

    [Test]
    public async Task SyntheticStoredOnLiveWorker_WithOtherPhone_IsLiveWorker()
    {
        // The address is the login key; the worker's phone text need not match it.
        var phone = UniquePhone();
        var synthetic = PhoneOnlyLogin.SyntheticEmail(phone);
        await CreateWorkerAsync(UniquePhone(), synthetic);

        Assert.That(await _lookup.IsLiveWorkerAsync(synthetic), Is.True);
    }

    [Test]
    public async Task SyntheticStoredOnRemovedWorker_IsNotLiveWorker()
    {
        var phone = UniquePhone();
        var synthetic = PhoneOnlyLogin.SyntheticEmail(phone);
        await CreateWorkerAsync(phone, synthetic, removed: true);

        Assert.That(await _lookup.IsLiveWorkerAsync(synthetic), Is.False);
    }

    [Test]
    public async Task LegacyWorkerWithoutEmail_MatchedByPhone_IsLiveWorker()
    {
        var phone = UniquePhone();
        await CreateWorkerAsync($"{phone[3..5]} {phone[5..7]} {phone[7..9]} {phone[9..]}", null);

        Assert.That(await _lookup.IsLiveWorkerAsync(PhoneOnlyLogin.SyntheticEmail(phone)), Is.True);
    }

    [Test]
    public async Task WorkerWithRealEmail_SamePhone_DoesNotMakeTheSyntheticLoginAWorker()
    {
        var phone = UniquePhone();
        await CreateWorkerAsync(phone, $"jane.doe+{Guid.NewGuid():N}@example.org");

        Assert.That(await _lookup.IsLiveWorkerAsync(PhoneOnlyLogin.SyntheticEmail(phone)), Is.False);
    }

    [Test]
    public async Task RealEmail_StoredOnLiveWorker_IsLiveWorker()
    {
        var email = $"jane.doe+{Guid.NewGuid():N}@example.org";
        await CreateWorkerAsync(null, email);

        Assert.That(await _lookup.IsLiveWorkerAsync(email), Is.True);
    }
}
