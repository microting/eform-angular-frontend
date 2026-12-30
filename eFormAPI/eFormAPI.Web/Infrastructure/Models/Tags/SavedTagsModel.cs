// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.Tags;

public class SavedTagsModel
{
    public List<SavedTagModel> TagList { get; set; }
        = new List<SavedTagModel>();
}