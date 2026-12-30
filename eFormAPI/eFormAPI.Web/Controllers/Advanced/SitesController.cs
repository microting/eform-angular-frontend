// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


namespace eFormAPI.Web.Controllers.Advanced;

using System.Collections.Generic;
using Infrastructure.Models.Sites;
using Microting.EformAngularFrontendBase.Infrastructure.Const;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions.Advanced;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

[Authorize]
public class SitesController(ISitesService sitesService) : Controller
{
    [HttpGet]
    [Route("api/sites/index")]
    [Authorize(Policy = AuthConsts.EformPolicies.Sites.Read)]
    public async Task<OperationDataResult<List<SiteModel>>> Index()
    {
        return await sitesService.Index();
    }

    [HttpGet]
    [Route("api/sites/dictionary")]
    [Authorize(Policy = AuthConsts.EformPolicies.Sites.Read)]
    public async Task<OperationDataResult<List<CommonDictionaryModel>>> GetSitesDictionary()
    {
        return await sitesService.GetSitesDictionary();
    }

    [HttpGet]
    [Route("api/sites/pairing")]
    [Authorize(Policy = AuthConsts.EformPolicies.Eforms.PairingRead)]
    public async Task<OperationDataResult<List<SiteModel>>> ReadPairing()
    {
        return await sitesService.Index();
    }

    [HttpGet]
    [Route("api/sites")]
    [Authorize(Policy = AuthConsts.EformPolicies.Sites.Read)]
    public async Task<OperationDataResult<SiteModel>> Read(int id)
    {
        return await sitesService.Read(id);
    }

    [HttpPut]
    [Route("api/sites")]
    [Authorize(Policy = AuthConsts.EformPolicies.Sites.Update)]
    public async Task<OperationResult> Update([FromBody] SiteUpdateModel updateModel)
    {
        return await sitesService.Update(updateModel);
    }

    [HttpDelete]
    [Route("api/sites")]
    [Authorize(Policy = AuthConsts.EformPolicies.Sites.Delete)]
    public async Task<OperationResult> Delete(int id)
    {
        return await sitesService.Delete(id);
    }
}