// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

#nullable enable
using System.Collections.Generic;
using JetBrains.Annotations;
using Microting.eForm.Infrastructure.Models;

namespace eFormAPI.Web.Infrastructure.Models.SelectableList;

public class AdvEntitySelectableGroupEditModel
{
    public required string Name { get; set; }
    public required string GroupUid { get; set; }
    public required string Description { get; set; }
    public List<EntityItem>? EntityItemModels { get; set; }
}