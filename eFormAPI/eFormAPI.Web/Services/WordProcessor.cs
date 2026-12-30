// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace eFormAPI.Web.Services;

using System;
using System.IO;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HtmlToOpenXml;

public class WordProcessor : IDisposable
{
    // Document
    private readonly WordprocessingDocument _wordProcessingDocument;

    public WordProcessor(string filepath)
    {
        _wordProcessingDocument = WordprocessingDocument.Open(filepath, true);
    }

    public WordProcessor(Stream stream)
    {
        _wordProcessingDocument = WordprocessingDocument.Open(stream, true);
    }

    /// <summary>
    /// Adds the HTML.
    /// </summary>
    /// <param name="html">The HTML.</param>
    public void AddHtml(string html)
    {
        var mainPart = _wordProcessingDocument.MainDocumentPart;
        if (mainPart == null)
        {
            mainPart = _wordProcessingDocument.AddMainDocumentPart();
            new Document(new Body()).Save(mainPart);
        }

        var converter = new HtmlConverter(mainPart);
        converter.ParseBody(html);
        mainPart.Document.Save();
    }

    public void Dispose()
    {
        _wordProcessingDocument.Save();
        //_wordProcessingDocument.Close();
        _wordProcessingDocument.Dispose();
    }
}