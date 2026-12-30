// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Permissions;

public class PermissionModel
{
    public int Id { get; set; }
    public string PermissionName { get; set; }
    public string ClaimName { get; set; }
    public int PermissionTypeId { get; set; }
    public string PermissionType { get; set; }
    public bool IsEnabled { get; set; }
}