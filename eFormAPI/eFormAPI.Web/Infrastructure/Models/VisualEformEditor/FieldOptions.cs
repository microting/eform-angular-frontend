// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.VisualEformEditor;

using System.Collections.Generic;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class FieldOptions
{
    public int? Id { get; set; }

    public int DisplayOrder { get; set; }

    public bool Selected { get; set; }

    public int Key { get; set; }

    public List<CommonTranslationsModel> Translates { get; set; }
        = new List<CommonTranslationsModel>();
}