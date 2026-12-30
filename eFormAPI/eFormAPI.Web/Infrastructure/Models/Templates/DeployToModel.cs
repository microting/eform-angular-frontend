// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using Microting.eForm.Dto;

namespace eFormAPI.Web.Infrastructure.Models.Templates;

public class DeployToModel
{
    public Template_Dto TemplateDto { get; set; }
    public List<SiteNameDto> SiteNamesDto { get; set; }
}