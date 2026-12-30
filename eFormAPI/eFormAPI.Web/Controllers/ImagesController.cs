// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.IO;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microting.eForm.Dto;
using Microting.eFormApi.BasePn.Abstractions;
using Microting.eFormApi.BasePn.Infrastructure.Helpers;

namespace eFormAPI.Web.Controllers;

using Microting.eFormApi.BasePn.Infrastructure.Database.Entities;

[Authorize]
public class ImagesController(
    IEFormCoreService coreHelper,
    ILocalizationService localizationService)
    : Controller
{
    [HttpGet]
    [Route("api/images/eform-images")]
    public async Task<IActionResult> GetImage(string fileName)
    {
        var filePath = PathHelper.GetEformSettingsImagesPath(fileName);
        string ext = Path.GetExtension(fileName).Replace(".", "");

        if (ext == "jpg")
        {
            ext = "jpeg";
        }
        string fileType = $"image/{ext}";

        var core = await coreHelper.GetCore();

        if (core.GetSdkSetting(Settings.s3Enabled).Result.ToLower() == "true")
        {
            var ss = await core.GetFileFromS3Storage($"{fileName}");

            Response.ContentLength = ss.ContentLength;

            return File(ss.ResponseStream, ss.Headers.ContentType);
        }

        if (!System.IO.File.Exists(filePath))
        {
            return NotFound($"Trying to find file at location: {filePath}");
        }

        var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
        return File(fileStream, fileType);
    }

    [HttpGet]
    [AllowAnonymous]
    [Route("api/images/login-page-images")]
    public async Task<IActionResult> GetLoginPageImage(string fileName)
    {
        var filePath = PathHelper.GetEformLoginPageSettingsImagesPath(fileName);
        string ext = Path.GetExtension(fileName).Replace(".", "");

        if (ext == "jpg")
        {
            ext = "jpeg";
        }

        string fileType = $"image/{ext}";
        var core = await coreHelper.GetCore();

        if (core.GetSdkSetting(Settings.s3Enabled).Result.ToLower() == "true")
        {
            var ss = await core.GetFileFromS3Storage($"{fileName}");

            Response.ContentLength = ss.ContentLength;

            return File(ss.ResponseStream, ss.Headers.ContentType);
        }

        if (!System.IO.File.Exists(filePath))
        {
            return NotFound($"Trying to find file at location: {filePath}");
        }

        var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
        return File(fileStream, fileType);
    }

    [HttpPost]
    [Authorize(Roles = EformRole.Admin)]
    [Route("api/images/login-page-images")]
    public async Task<IActionResult> PostLoginPageImages(IFormFile file)
    {
        var iUploadedCnt = 0;

        var saveFolder = PathHelper.GetEformLoginPageSettingsImagesPath();
        if (string.IsNullOrEmpty(saveFolder))
        {
            return BadRequest(localizationService.GetString("FolderError"));
        }
        Directory.CreateDirectory(saveFolder);

        if (file.Length > 0)
        {
            var filePath = Path.Combine(saveFolder, Path.GetFileName(file.FileName));
            await using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
                var core = await coreHelper.GetCore();
                if (core.GetSdkSetting(Settings.swiftEnabled).Result.ToLower() == "true" || core.GetSdkSetting(Settings.s3Enabled).Result.ToLower() == "true")
                {
                    await core.PutFileToStorageSystem(filePath, file.FileName);
                }
            }
            iUploadedCnt++;
        }

        if (iUploadedCnt > 0)
        {
            return Ok();
        }
        return BadRequest(localizationService.GetString("InvalidRequest"));
    }

    [HttpPost]
    [Authorize(Roles = EformRole.Admin)]
    [Route("api/images/eform-images")]
    public async Task<IActionResult> PostEformImages(IFormFile file)
    {
        var iUploadedCnt = 0;
        var saveFolder = PathHelper.GetEformSettingsImagesPath();
        if (string.IsNullOrEmpty(saveFolder))
        {
            return BadRequest(localizationService.GetString("FolderError"));
        }
        Directory.CreateDirectory(saveFolder);

        if (file.Length > 0)
        {
            var filePath = Path.Combine(saveFolder, Path.GetFileName(file.FileName));
            await using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
                var core = await coreHelper.GetCore();
                if (core.GetSdkSetting(Settings.swiftEnabled).Result.ToLower() == "true" || core.GetSdkSetting(Settings.s3Enabled).Result.ToLower() == "true")
                {
                    await core.PutFileToStorageSystem(filePath, file.FileName);
                }
            }
            iUploadedCnt++;
        }

        if (iUploadedCnt > 0)
        {
            return Ok();
        }
        return BadRequest(localizationService.GetString("InvalidRequest"));
    }
}