// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using Microsoft.Extensions.Configuration;

namespace eFormAPI.Web.Hosting.Settings;

public static class ConfigurationBuilderExtensions
{
    public static IConfigurationBuilder AddEfConfiguration(
        this IConfigurationBuilder builder,
        string connectionString)
    {
        return builder.Add(new EfConfigurationSource(connectionString));
    }
}