// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;
using Microting.eForm.Infrastructure.Models;

namespace eFormAPI.Web.Infrastructure.Models.SearchableList;

public class AdvEntitySearchableGroupEditModel
{
    public string Name { get; set; }
    public string GroupUid { get; set; }
    public string Description { get; set; }
    public List<EntityItem> EntityItemModels { get; set; }
}