// Copyright (c) 2007 - 2027 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

#nullable enable
namespace eFormAPI.Web.Infrastructure.Helpers;

using System;
using System.Linq;
using System.Linq.Expressions;
using Microting.eForm.Infrastructure.Constants;
using Microting.eForm.Infrastructure.Data.Entities;

/// <summary>
/// The five-year rule for resigned workers (René, 29 Dec 2026; it applies to existing customers too): a worker whose
/// resign date is more than <see cref="Years"/> years ago is no longer listed anywhere: no worker list, site list or
/// picker. Reports, case history, PDFs and the data the worker collected keep their name, and a worker referenced by
/// stored data still resolves by id; only lists use this rule. It is worked out at read time from the SDK
/// <c>Worker.ResignedAtDate</c>; nothing stored changes.
/// <para>
/// The boundary: a worker resigned on exactly the same calendar day <see cref="Years"/> years ago is still listed (the
/// mark is reached, not passed); from the next day on they are hidden. "Today" is the Danish calendar date, as the resign
/// date is entered. A resigned worker with no date (null, or DateTime.MinValue as the old page stores it) is listed.
/// </para>
/// <para>
/// A host copy of the BackendConfiguration plugin's <c>ResignedWorkerRetention</c> (plugin PR #1760): the host cannot
/// reference the plugin. Keep the two the same.
/// </para>
/// </summary>
public static class ResignedWorkerRetention
{
    public const int Years = 5;

    /// <summary>A stored resign date before this is "no date" (the old page stores DateTime.MinValue).</summary>
    public static readonly DateTime NoDateBefore = new(1900, 1, 1);

    private static readonly Lazy<TimeZoneInfo> Copenhagen =
        new(() => TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen"));

    /// <summary>The earliest resign date that is still listed at <paramref name="utcNow"/> (its Danish calendar day).</summary>
    public static DateTime ListedFrom(DateTime utcNow) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), Copenhagen.Value).Date
            .AddYears(-Years);

    public static DateTime ListedFrom() => ListedFrom(DateTime.UtcNow);

    /// <summary>The rule for one worker. <see cref="WorkerIsListed"/> states it for SQL: keep the two the same.</summary>
    public static bool IsListed(bool resigned, DateTime? resignedAt, DateTime listedFrom) =>
        !resigned || resignedAt == null || resignedAt.Value < NoDateBefore || resignedAt.Value >= listedFrom;

    /// <summary><see cref="IsListed"/> as a query on SDK workers.</summary>
    public static Expression<Func<Worker, bool>> WorkerIsListed(DateTime listedFrom) =>
        w => !w.Resigned || w.ResignedAtDate == null || w.ResignedAtDate < NoDateBefore
             || w.ResignedAtDate >= listedFrom;

    /// <summary>The SDK workers that are no longer listed.</summary>
    public static IQueryable<Worker> WhereNotListed(this IQueryable<Worker> workers, DateTime listedFrom) =>
        workers.Where(Not(WorkerIsListed(listedFrom)));

    /// <summary>
    /// A site is listed unless every live worker on it is resigned and the last of them resigned before
    /// <paramref name="listedFrom"/>. A site with an active worker, one resigned within the window, or no worker at all
    /// stays listed.
    /// </summary>
    public static Expression<Func<Site, bool>> SiteIsListed(DateTime listedFrom) =>
        s => !s.SiteWorkers.Any(sw => sw.WorkflowState != Constants.WorkflowStates.Removed)
             || s.SiteWorkers.Any(sw => sw.WorkflowState != Constants.WorkflowStates.Removed
                                        && (sw.Worker == null
                                            || !sw.Worker.Resigned
                                            || sw.Worker.ResignedAtDate == null
                                            || sw.Worker.ResignedAtDate < NoDateBefore
                                            || sw.Worker.ResignedAtDate >= listedFrom));

    /// <summary>The SDK sites that are listed (see <see cref="SiteIsListed"/>).</summary>
    public static IQueryable<Site> WhereListed(this IQueryable<Site> sites, DateTime listedFrom) =>
        sites.Where(SiteIsListed(listedFrom));

    /// <summary>The SDK sites that are no longer listed (see <see cref="SiteIsListed"/>).</summary>
    public static IQueryable<Site> WhereNotListed(this IQueryable<Site> sites, DateTime listedFrom) =>
        sites.Where(Not(SiteIsListed(listedFrom)));

    private static Expression<Func<T, bool>> Not<T>(Expression<Func<T, bool>> predicate) =>
        Expression.Lambda<Func<T, bool>>(Expression.Not(predicate.Body), predicate.Parameters);
}
