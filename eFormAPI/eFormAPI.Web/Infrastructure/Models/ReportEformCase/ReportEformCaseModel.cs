// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.


namespace eFormAPI.Web.Infrastructure.Models.ReportEformCase;

using System;
using System.Collections.Generic;
    
public class ReportEformCaseModel
{

    public int Id { get; set; }

    public DateTime? MicrotingSdkCaseDoneAt { get; set; }

    public int MicrotingSdkCaseId { get; set; }

    public int? EFormId { get; set; }

    public string DoneBy { get; set; } // worker name
        
    // public int PostsCount { get; set; } 

    public int ImagesCount { get; set; }

    public List<string> CaseFields { get; set; }
        = new List<string>();
}