// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace eFormAPI.Web.Infrastructure.Models.SelectableList;

using Microting.eFormApi.BasePn.Infrastructure.Models.Common;

public class AdvEntitySelectableGroupListRequestModel: PaginationModel
{
    public string Sort { get; set; }

    public string NameFilter { get; set; }

    public bool IsSortDsc { get; set; }
}