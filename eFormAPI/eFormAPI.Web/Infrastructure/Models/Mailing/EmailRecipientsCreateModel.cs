// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.Mailing;

using System.Collections.Generic;

public class EmailRecipientsCreateModel
{
    public string NewTags { get; set; }

    public List<int> TagsIds { get; set; }
        = new List<int>();

    public List<EmailRecipientCreateModel> EmailRecipientsList { get; set; }
        = new List<EmailRecipientCreateModel>();
}