// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.VisualEformEditor;

using System.Collections.Generic;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class EformVisualEditorCreateModel
{
    public int? Id { get; set; }

    /// <summary>
    /// Translates for eform label and description with languageId
    /// </summary>
    public List<CommonTranslationsModel> Translations { get; set; }
        = new();

    public List<int> TagIds { get; set; } = new();

    public int? Position { get; set; }

    public List<EformVisualEditorCreateModel> CheckLists { get; set; } = new();

    public List<VisualEditorFields> Fields { get; set; } = new();

    public int? TempId { get; set; }

    public int? ParentChecklistId { get; set; }

    public bool QuickSync { get; set; }

    public bool DoneButtonEnabled { get; set; }

    public EformDocxReportHeadersModel DocxReportHeaders { get; set; }
}