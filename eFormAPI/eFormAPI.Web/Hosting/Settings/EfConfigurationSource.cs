// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using Microsoft.Extensions.Configuration;

namespace eFormAPI.Web.Hosting.Settings;

public class EfConfigurationSource : IConfigurationSource
{
    private readonly string _connectionString;

    public EfConfigurationSource(string connectionString)
    {
        _connectionString = connectionString;
    }

    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return new EfConfigurationProvider(_connectionString);
    }
}