// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class SDKSettingsModel
{
    public string CustomerNo { get; set; }
    public string LogLevel { get; set; }
    public string LogLimit { get; set; }
    public string FileLocationPicture { get; set; }
    public string FileLocationPdf { get; set; }
    public string FileLocationReports { get; set; }
    public string HttpServerAddress { get; set; }
        
        
}