// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Mailing;

using System.Collections.Generic;

public class CasePostCreateModel
{
    public int From { get; set; }
    public List<int> ToRecipientsIds { get; set; }
    public List<int> ToTagsIds { get; set; }
    public string Subject { get; set; }
    public string Text { get; set; }
    public bool AttachReport { get; set; }
    public bool AttachLinkToCase { get; set; }
    public int CaseId { get; set; }
    public int TemplateId { get; set; }
}