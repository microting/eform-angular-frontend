// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;

namespace eFormAPI.Web.Infrastructure.Models.Mailing;

using System.Collections.Generic;

public class CasePostsListModel
{
    public string EFormName { get; set; }
    public DateTime CaseDoneAt { get; set; }
    public int CaseId { get; set; }
    public string WorkerName { get; set; }
    public int Total { get; set; }
    public bool PdfReportAvailable { get; set; }

    public List<KeyValueStringModel> AdditionalFields { get; set; }
        = new List<KeyValueStringModel>();

    public List<CasePostModel> CasePostsList { get; set; }
        = new List<CasePostModel>();
}