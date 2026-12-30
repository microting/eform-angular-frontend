// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using eFormAPI.Web.Hosting.Enums;

namespace eFormAPI.Web.Infrastructure.Models.Plugins;

public class InstalledPluginModel
{
    public int Id { get; set; }
    public string PluginId { get; set; }
    public string Name { get; set; }
    public string Version { get; set; }
    public string VersionAvailable { get; set; }
    public string BaseUrl { get; set; }
    public PluginStatus Status { get; set; }
    public string ConnectionString { get; set; }

}