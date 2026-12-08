using System.Linq;
using eFormAPI.Web.Services;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

/// <summary>
/// #8274: host paths that must keep a phone-only login (UserName = E.164, synthetic e-mail) in
/// shape. Pure units: the methods under test hold the rule, their callers only feed them rows.
/// </summary>
[TestFixture]
public class PhoneOnlyShapeTests
{
    private const string E164 = "+4520000001";
    private static readonly string Synthetic = PhoneOnlyLogin.SyntheticEmail(E164);

    [Test]
    public void FixUserToWorkerLinks_SkipsPhoneOnlyUsers()
    {
        var users = new[]
        {
            new EformUser { Id = 2, UserName = E164, Email = Synthetic },
            new EformUser { Id = 3, UserName = "jane.doe@example.org", Email = "jane.doe@example.org" },
        };

        var linked = Startup.UsersToLinkToWorkers(users).Select(u => u.Id);

        Assert.That(linked, Is.EqualTo(new[] { 3 }), "a worker never gets the synthetic address");
    }

    [TestCase("20000001")]
    [TestCase("20 00 00 01")]
    [TestCase("+45 20 00 00 01")]
    [TestCase("004520000001")]
    public void LiveWorker_PhoneOnlyLogin_MatchesWorkerByPhone(string storedPhone)
        => Assert.That(WorkerAccountLookup.IsPhoneOnlyWorker(Synthetic, new[] { "+4520000002", storedPhone }),
            Is.True);

    [Test]
    public void LiveWorker_PhoneOnlyLogin_OtherNumberOrRealAddress_NoMatch()
    {
        Assert.That(WorkerAccountLookup.IsPhoneOnlyWorker(Synthetic, new[] { "20000002" }), Is.False);
        Assert.That(WorkerAccountLookup.IsPhoneOnlyWorker(Synthetic, new string[] { null, "" }), Is.False);
        Assert.That(WorkerAccountLookup.IsPhoneOnlyWorker("jane.doe@example.org", new[] { "20000001" }), Is.False,
            "a real address is matched by e-mail, never by phone");
        Assert.That(WorkerAccountLookup.IsPhoneOnlyWorker("@" + PhoneOnlyLogin.Domain, new[] { "20000001" }), Is.False);
    }
}
