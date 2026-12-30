// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models;

public class WorkerCreateModel
{
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public int CustomerNo { get; set; }
    public int SiteId { get; set; }
}