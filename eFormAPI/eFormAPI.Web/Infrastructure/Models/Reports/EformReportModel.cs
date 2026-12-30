// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Reports;

public class EformReportModel
{
    public int Id { get; set; }
    public int TemplateId { get; set; }
    public string Description { get; set; }
    public string HeaderImage { get; set; }
    public string HeaderVisibility { get; set; }
    public bool IsDateVisible { get; set; }
    public bool IsWorkerNameVisible { get; set; }
}