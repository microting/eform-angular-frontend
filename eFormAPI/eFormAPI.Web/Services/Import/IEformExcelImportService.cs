// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services.Import;

using System.Collections.Generic;
using System.IO;
using Infrastructure.Models.Import;

public interface IEformExcelImportService
{
    List<EformImportExcelModel> EformImport(Stream excelStream);
}