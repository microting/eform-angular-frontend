// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class S3SettingsModel
{
    public bool S3Enabled { get; set; }
    public string S3AccessKeyId  { get; set; }
    public string S3SecrectAccessKey { get; set; }
    public string S3Endpoint { get; set; }
    public string S3BucketName { get; set; }
}