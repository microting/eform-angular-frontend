// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Folders;

using System;
using System.Collections.Generic;

public class FolderDtoModel
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public int? ParentId { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int? MicrotingUId { get; set; }
    public bool IsLocked { get; set; }
    public bool IsEditable { get; set; }
    public bool ManagedByPlugin { get; set; }
    public List<FolderDtoModel> Children { get; set; }
        = new List<FolderDtoModel>();
}