// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.DeviceUsers;

public class DeviceUser
{
    public int SiteId { get; set; }
    public int? SiteUid { get; set; }
    public string SiteName { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public int? CustomerNo { get; set; }
    public int? OtpCode { get; set; }
    public int? UnitId { get; set; }
    public int? UnitUid { get; set; }
    public int? WorkerUid { get; set; }
    public int LanguageId { get; set; }
    public string Language { get; set; }
    public string LanguageCode { get; set; }
    public bool IsLocked { get; set; }
    public string PinCode { get; set; }
    public string EmployeeNo { get; set; }
}