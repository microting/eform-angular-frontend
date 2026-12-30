// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Auth;

using System.Collections.Generic;
using System.Security.Claims;

public class AuthItem
{
    public long TimeStamp { get; set; }

    public List<Claim> Claims { get; set; }
        = new List<Claim>();
}