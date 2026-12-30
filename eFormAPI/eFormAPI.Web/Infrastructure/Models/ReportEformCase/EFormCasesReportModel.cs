// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


namespace eFormAPI.Web.Infrastructure.Models.ReportEformCase;

using System.Collections.Generic;
using System;

public class EFormCasesReportModel
{
    public EformReportHeaders TextHeaders { get; set; }

    public string TemplateName { get; set; }

    public List<string> DescriptionBlocks { get; set; } =
        new List<string>();

    public List<KeyValuePair<List<string>, List<string>>> ImageNames { get; set; } =
        new List<KeyValuePair<List<string>, List<string>>>();

    /*public List<ReportEformCasePostModel> Posts { get; set; } =
        new List<ReportEformCasePostModel>();*/

    public List<KeyValuePair<int, string>> ItemHeaders { get; set; } =
        new List<KeyValuePair<int, string>>();

    public List<ReportEformCaseModel> Items { get; set; } =
        new List<ReportEformCaseModel>();

    public DateTime? FromDate { get; set; }

    public DateTime? ToDate { get; set; }
}