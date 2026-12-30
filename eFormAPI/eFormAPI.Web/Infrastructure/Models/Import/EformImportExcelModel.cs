// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Infrastructure.Models.Import;

using System.Collections.Generic;

public class EformImportExcelModel
{
    public string Name { get; set; }
    public string EformXML { get; set; }

    public int ExcelRow { get; set; }

    public List<string> Tags { get; set; }
        = new List<string>();

    public string ReportH1 { get; set; }

    public string ReportH2 { get; set; }

    public string ReportH3 { get; set; }

    public string ReportH4 { get; set; }

    public string ReportH5 { get; set; }
}