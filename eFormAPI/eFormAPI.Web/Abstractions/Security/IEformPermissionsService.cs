// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Threading.Tasks;

namespace eFormAPI.Web.Abstractions.Security;

public interface IEformPermissionsService
{
    Task<bool> CheckEform(int eformId, string claimName);
}