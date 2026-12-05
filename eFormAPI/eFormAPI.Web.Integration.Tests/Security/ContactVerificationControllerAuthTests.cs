using System.Linq;
using System.Reflection;
using eFormAPI.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Security;

/// <summary>Pins who may call what: the self actions need any signed-in user, the admin actions need the Admin role.</summary>
[TestFixture]
public class ContactVerificationControllerAuthTests
{
    private static AuthorizeAttribute[] MethodAuth(string name) =>
        typeof(ContactVerificationController).GetMethod(name)!
            .GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToArray();

    [Test]
    public void Controller_RequiresSignedInUser_WithNoRole()
    {
        var attrs = typeof(ContactVerificationController).GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToArray();
        Assert.That(attrs, Has.Length.EqualTo(1));
        Assert.That(attrs[0].Roles, Is.Null);
        Assert.That(attrs[0].Policy, Is.Null);
    }

    [TestCase("GetOwnStatus")]
    [TestCase("SendOwnCode")]
    [TestCase("ConfirmOwn")]
    public void SelfActions_AddNoRoleRequirement(string action) =>
        Assert.That(MethodAuth(action), Is.Empty, "the self actions rely on the plain class-level [Authorize]");

    [TestCase("GetStatus")]
    [TestCase("SendCode")]
    [TestCase("Confirm")]
    public void AdminActions_RequireTheAdminRole(string action)
    {
        var attrs = MethodAuth(action);
        Assert.That(attrs, Has.Length.EqualTo(1));
        Assert.That(attrs[0].Roles, Is.EqualTo(EformRole.Admin));
    }
}
