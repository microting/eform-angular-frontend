// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Mailing;

public class CasePostsRequest
{
    public string Sort { get; set; }
    public int PageIndex { get; set; }
    public int PageSize { get; set; }
    public bool IsSortDsc { get; set; }
    public int Offset { get; set; }
    public int TemplateId { get; set; }
    public int CaseId { get; set; }
}