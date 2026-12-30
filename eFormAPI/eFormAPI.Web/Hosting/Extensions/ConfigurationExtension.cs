// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using Microsoft.Extensions.Configuration;

namespace eFormAPI.Web.Hosting.Extensions;

public static class ConfigurationExtension
{
    public static string MyConnectionString(this IConfiguration configuration)
    {
        return configuration.GetConnectionString("DefaultConnection");
    }
}