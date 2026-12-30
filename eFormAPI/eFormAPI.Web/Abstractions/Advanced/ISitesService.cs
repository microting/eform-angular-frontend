// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System.Threading.Tasks;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Abstractions.Advanced;

using System.Collections.Generic;
using Infrastructure.Models.Sites;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public interface ISitesService
{
    Task<OperationDataResult<List<CommonDictionaryModel>>> GetSitesDictionary();
    Task<OperationDataResult<List<SiteModel>>> Index();
    Task<OperationDataResult<SiteModel>> Read(int id);
    Task<OperationResult> Update(SiteUpdateModel updateModel);
    Task<OperationResult> Delete(int id);
}