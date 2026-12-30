// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Mailing;

using System.Collections.Generic;
using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class EmailRecipientsRequestModel : PaginationModel
{
    public string Sort { get; set; }
        
    public bool IsSortDsc { get; set; }
        
    public List<int> TagIds { get; set; }
        = new List<int>();
}