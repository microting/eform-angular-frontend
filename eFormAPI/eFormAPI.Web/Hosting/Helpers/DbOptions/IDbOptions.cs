// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Hosting.Helpers.DbOptions;

using Microting.EformAngularFrontendBase.Infrastructure.Data;
using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;

public interface IDbOptions<out T> : IOptionsSnapshot<T> where T : class, new()
{
    Task UpdateDb(Action<T> applyChanges, BaseDbContext dbContext);
}