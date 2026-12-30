// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.ReportEformCase;

using System;
using System.Collections.Generic;

public class ReportEformCasePostModel
{
    public int PostId { get; set; }
    public int CaseId { get; set; }
    public string Comment { get; set; }

    public List<string> SentTo { get; set; }
        = new List<string>();

    public List<string> SentToTags { get; set; }
        = new List<string>();

    public DateTime? PostDate { get; set; }
}