// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Mailing;

using System;
using System.Collections.Generic;

public class CasePostModel
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string From { get; set; }
    public string Subject { get; set; }
    public string Text { get; set; }

    public List<string> ToRecipients { get; set; }
        = new List<string>();

    public List<string> ToRecipientsTags { get; set; }
        = new List<string>();
}