// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
using System.Collections.Generic;

namespace eFormAPI.Web.Infrastructure.Models.Templates;

public class TemplateListModel
{
    public TemplateListModel()
    {
    }

    public TemplateListModel(int numOfElements, int pageNum, List<TemplateDto> templates)
    {
        NumOfElements = numOfElements;
        PageNum = pageNum;
        Templates = templates;
    }

    public int NumOfElements { get; set; }

    public int PageNum { get; set; }

    public List<TemplateDto> Templates { get; set; }
}