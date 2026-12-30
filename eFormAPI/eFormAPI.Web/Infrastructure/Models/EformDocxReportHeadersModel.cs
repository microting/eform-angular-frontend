// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models;

using System.ComponentModel.DataAnnotations;
public class EformDocxReportHeadersModel
{
    public string H1 { get; set; }

    public string H2 { get; set; }

    public string H3 { get; set; }

    public string H4 { get; set; }

    public string H5 { get; set; }

    [Required]
    public int TemplateId { get; set; }
}