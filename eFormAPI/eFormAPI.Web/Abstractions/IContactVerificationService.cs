using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions;

/// <summary>
/// Confirming a user's phone (SMS code) and e-mail (mail with link and code) through my.microting.com.
/// Only in Shadow or Central mode, only for a user with a my.microting.com/central account; otherwise
/// nothing is available and my.microting.com is not asked. A refusal's message is the portal's reason.
/// </summary>
public interface IContactVerificationService
{
    Task<OperationDataResult<ContactSelfStatusModel>> GetStatusAsync(int userId, CancellationToken ct);

    Task<OperationDataResult<ContactSendResultModel>> SendCodeAsync(int userId, ContactSendModel model,
        CancellationToken ct);

    Task<OperationDataResult<ContactConfirmResultModel>> ConfirmAsync(int userId, ContactConfirmModel model,
        CancellationToken ct);

    /// <summary>One row per distinct asked e-mail, in the asked order.</summary>
    Task<OperationDataResult<List<ContactUserStatusModel>>> GetStatusByEmailsAsync(string[] emails,
        CancellationToken ct);

    Task<OperationDataResult<ContactSendResultModel>> SendCodeByEmailAsync(ContactAdminSendModel model,
        CancellationToken ct);

    Task<OperationDataResult<ContactConfirmResultModel>> ConfirmByEmailAsync(ContactAdminConfirmModel model,
        CancellationToken ct);
}
