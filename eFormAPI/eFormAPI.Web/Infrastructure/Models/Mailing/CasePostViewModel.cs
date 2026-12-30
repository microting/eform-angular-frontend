// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Mailing;

using System.Collections.Generic;

public class CasePostViewModel
{
    public int Id { get; set; }
    public List<string> ToRecipients { get; set; }
    public List<string> ToRecipientsTags { get; set; }
    public string Subject { get; set; }
    public string Text { get; set; }
    public bool AttachReport { get; set; }
    public bool AttachLinkToCase { get; set; }
}