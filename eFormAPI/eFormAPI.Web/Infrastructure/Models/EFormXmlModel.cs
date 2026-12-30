// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models;

public class EFormXmlModel
{
    public string EFormXml { get; set; }
    public string NewTag { get; set; }
    public List<int> TagIds { get; set; }

    public EFormXmlModel()
    {
        TagIds = new List<int>();
    }
}