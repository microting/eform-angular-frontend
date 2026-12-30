// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.ReportEformCase;

using System.ComponentModel.DataAnnotations;
public class EFormCaseReportRequest
{
    [Required]
    public int TemplateId { get; set; }

    [Required]
    public string DateFrom { get; set; }

    [Required]
    public string DateTo { get; set; }
}