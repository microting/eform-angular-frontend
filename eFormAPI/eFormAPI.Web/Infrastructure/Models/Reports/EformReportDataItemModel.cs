// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.Reports;

public class EformReportDataItemModel
{
    public int Id { get; set; }
    public int DataItemId { get; set; }

    public string Label { get; set; }
    public string FieldType { get; set; }

    public int Position { get; set; }
    public bool Visibility { get; set; }
    public bool IsNewPageItem { get; set; }

    public List<EformKeyValuePairModel> KeyValuePairList { get; set; }
        = new List<EformKeyValuePairModel>();

    public List<EformReportDataItemModel> DataItemList =
        new List<EformReportDataItemModel>();
}