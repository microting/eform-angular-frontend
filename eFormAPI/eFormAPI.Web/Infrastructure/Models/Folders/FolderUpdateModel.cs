// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Folders;

using System.Collections.Generic;

public class FolderUpdateModel
{
    public int Id { get; set; }

    public int? ParentId { get; set; }

    public List<FolderTranslationModel> Translations { get; set; }
        = new List<FolderTranslationModel>();
}