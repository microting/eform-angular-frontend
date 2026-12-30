// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models;

public class DeviceUserModel
{
    public int Id { get; set; }
    public string UserFirstName { get; set; }
    public string UserLastName { get; set; }
    public int Language { get; set; }
    public string LanguageCode { get; set; }
}