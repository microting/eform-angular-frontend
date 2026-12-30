// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System.Linq;
using System.Reflection;
using Castle.Core.Internal;
using eFormAPI.Web.Abstractions;
using Microsoft.Extensions.Localization;

namespace eFormAPI.Web.Services;

public class LocalizationService(IStringLocalizerFactory factory) : ILocalizationService
{
    private readonly IStringLocalizer _localizer = factory.Create("SharedResource",
        Assembly.GetEntryAssembly().FullName);

    public string GetString(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return key;
        }
        var str = _localizer[key];
        return str.Value;
    }

    public string GetStringWithFormat(string format,
        params object[] args)
    {
        if (string.IsNullOrEmpty(format))
        {
            return format;
        }

        var message = _localizer[format];
        if (message?.Value == null)
        {
            return null;
        }

        if (args != null && args.Any())
        {
            return string.Format(message.Value, args);
        }

        return message.Value;
    }
}