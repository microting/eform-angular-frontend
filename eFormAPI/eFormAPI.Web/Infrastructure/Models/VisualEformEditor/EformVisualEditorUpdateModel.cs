// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.VisualEformEditor;

using System.Collections.Generic;

public class EformVisualEditorUpdateModel
{
    // parent checklist
    public EformVisualEditorModel Checklist { get; set; }

    // checklist ids for delete
    public List<int> ChecklistForDelete { get; set; }
        = new List<int>();

    // checklist models for create
    public List<EformVisualEditorModel> ChecklistForCreate { get; set; }
        = new List<EformVisualEditorModel>();

    // field ids for delete
    public List<int> FieldForDelete { get; set; }
        = new List<int>();

    // field models for create
    public List<VisualEditorFields> FieldForCreate { get; set; }
        = new List<VisualEditorFields>();

    // field models for update
    public List<VisualEditorFields> FieldForUpdate { get; set; }
        = new List<VisualEditorFields>();

    // checklist models for update
    public List<EformVisualEditorModel> ChecklistForUpdate { get; set; }
        = new List<EformVisualEditorModel>();

    public bool QuickSync { get; set; }
}