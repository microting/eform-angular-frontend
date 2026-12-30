// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


using Microsoft.Extensions.Logging;
using Sentry;

namespace eFormAPI.Web.Controllers.Eforms;

using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;
using Microting.EformAngularFrontendBase.Infrastructure.Const;

[Authorize]
public class AudioController(IEFormCoreService coreHelper, ILogger<AudioController> logger)
    : Controller
{
    [HttpGet]
    [Route("api/audio/eform-audio")]
    [Authorize(Policy = AuthConsts.EformPolicies.Cases.CasesRead)]
    public async Task<IActionResult> GetAudio(string fileName)
    {
        try
        {
            var core = await coreHelper.GetCore();

            if (core.GetSdkSetting(Settings.s3Enabled).Result.ToLower() == "true")
            {
                var ss = await core.GetFileFromS3Storage($"{fileName}");

                Response.ContentLength = ss.ContentLength;

                return File(ss.ResponseStream, ss.Headers.ContentType);
            }

            var filePath = PathHelper.GetAudioPath(fileName);
            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            //result.Content = new StreamContent(stream);
            //result.Content.Headers.ContentType =
            //    new MediaTypeHeaderValue("application/octet-stream");
            //result.Content.Headers.ContentLength = stream.Length;
            //result.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, stream.Length);
            Response.Headers["Accept-Ranges"] = "bytes";
            Response.Headers.Remove("Cache-Control");
            return File(stream, "audio/wav");
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            return NotFound($"Trying to find file at location: {fileName}, exception is: {e.Message}");
        }
    }
}