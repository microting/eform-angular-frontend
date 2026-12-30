// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.ComponentModel.DataAnnotations;

namespace eFormAPI.Web.Infrastructure.Models.Settings.Initial;

public class ConnectionStringSDKModel
{
    [Required] public string Host { get; set; }
    [Required] public string Database { get; set; }
    [Required] public string Auth { get; set; }
    [Required] public string Token { get; set; }
    [Required] public int Port { get; set; }
    [Required] public string SqlServerType { get; set; }
    [Required] public bool PrefixAllDatabases { get; set; }
}