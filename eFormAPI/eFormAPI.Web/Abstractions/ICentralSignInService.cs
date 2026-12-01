using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.Auth;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions;

/// <summary>
/// Turns a FULLY validated central assertion (<see cref="AssertionKind.Central"/>) into this
/// tenant's own session for the linked local user. It validates nothing about the assertion
/// and never provisions: an account my.microting.com has not been linked to here is refused.
/// </summary>
public interface ICentralSignInService
{
    Task<OperationDataResult<EformAuthorizeResult>> SignInAsync(DelegatedAssertion assertion, CancellationToken ct);
}
