// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;

namespace eFormAPI.Web.Infrastructure.Helpers;

using System.Collections;
using System.Linq;

public static class ReflectionSetProperty
{
    /// <summary>
    /// Set property by path.
    /// </summary>
    /// <param name="target">object for set</param>
    /// <param name="property">path to property. must be separated by dots. for example:
    /// target = {x:{list:[1,2,3]}}; path = 'x.list.1'; setTo = 2; returns {x:{list:[2,2,3]}}</param>
    /// <param name="setTo">the value to set for path</param>
    public static void SetProperty(object target, string property, object setTo)
    {
        try
        {
            var parts = property.Split('.');
            // if target object is List and target object no end target -
            // we need cast to IList and get value by index
            if (target.GetType().Namespace == "System.Collections.Generic" && parts.Length != 1)
            {
                var targetList = (IList)target;
                var value = targetList[int.Parse(parts.First())];
                SetProperty(value, string.Join(".", parts.Skip(1)), setTo);
            }
            else
            {
                var prop = target.GetType().GetProperty(parts[0]);
                if (parts.Length == 1)
                {
                    // last property
                    prop.SetValue(target, setTo, null);
                }
                else
                {
                    // Not at the end, go recursive
                    var value = prop.GetValue(target);
                    SetProperty(value, string.Join(".", parts.Skip(1)), setTo);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"fail: {ex.Message}");
            Console.WriteLine($"      {ex.StackTrace}");
            throw;
        }

    }
}