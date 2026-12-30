// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using Microting.eForm.Dto;

namespace eFormAPI.Web.Infrastructure.Models.Cases.Response;

public class CaseListModel
{
    public int NumOfElements { get; set; }
    public int PageNum { get; set; }
    public List<Case> Cases { get; set; }
}