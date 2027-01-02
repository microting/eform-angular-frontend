// Copyright (c) 2007 - 2027 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Helpers;
using eFormAPI.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microting.eForm.Dto;
using Microting.eForm.Infrastructure;
using Microting.eForm.Infrastructure.Constants;
using Microting.eForm.Infrastructure.Data.Entities;
using NUnit.Framework;

namespace eFormAPI.Web.Tests;

/// <summary>
/// The five-year rule for resigned workers (René, 29 Dec 2026; it applies to existing customers too), host side: a
/// worker resigned more than five years ago is no longer listed in the device users, sites and workers lists or the
/// pickers they feed. One resigned exactly five years ago today is still listed (the mark is reached, not passed). Pure
/// units: the rule and its queries run against the EF in-memory provider; the MariaDB translation is covered by the
/// integration suite on CI.
/// </summary>
[TestFixture]
public class ResignedWorkerRetentionTests
{
    private static readonly DateTime Now = new(2026, 12, 29, 15, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime ListedFrom = ResignedWorkerRetention.ListedFrom(Now);

    private MicrotingDbContext _db = null!;

    [SetUp]
    public void Setup() =>
        _db = new MicrotingDbContext(new DbContextOptionsBuilder<MicrotingDbContext>()
            .UseInMemoryDatabase($"resigned-worker-retention-{Guid.NewGuid()}").Options);

    [TearDown]
    public async Task TearDown() => await _db.DisposeAsync();

    [Test]
    public void Rule_Boundary_ExactlyFiveYearsIsListed_TheDayAfterIsNot()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ListedFrom, Is.EqualTo(new DateTime(2021, 12, 29)));
            Assert.That(ResignedWorkerRetention.IsListed(true, new DateTime(2021, 12, 29), ListedFrom), Is.True);
            Assert.That(ResignedWorkerRetention.IsListed(true, new DateTime(2021, 12, 28), ListedFrom), Is.False);
            Assert.That(ResignedWorkerRetention.IsListed(true, null, ListedFrom), Is.True, "no date: listed");
            Assert.That(ResignedWorkerRetention.IsListed(true, DateTime.MinValue, ListedFrom), Is.True,
                "the old page's no date: listed");
            // 23:30 UTC on 28 Dec is already 29 Dec in Denmark: today is the Danish date.
            Assert.That(ResignedWorkerRetention.ListedFrom(new DateTime(2026, 12, 28, 23, 30, 0, DateTimeKind.Utc)),
                Is.EqualTo(new DateTime(2021, 12, 29)));
            Assert.That(ResignedWorkerRetention.IsListed(false, new DateTime(2000, 1, 1), ListedFrom), Is.True,
                "an active worker is always listed");
        });
    }

    [Test]
    public async Task Sites_HidesOnlyThoseWhoseWorkersResignedMoreThanFiveYearsAgo()
    {
        var active = await SiteAsync(Worker(false, null));
        var hidden = await SiteAsync(Worker(true, ListedFrom.AddDays(-1)));
        var recent = await SiteAsync(Worker(true, ListedFrom.AddDays(1)));
        var boundary = await SiteAsync(Worker(true, ListedFrom));
        var noDate = await SiteAsync(Worker(true, null));
        var minValue = await SiteAsync(Worker(true, DateTime.MinValue));
        var noWorker = await SiteAsync();
        var mixed = await SiteAsync(Worker(true, ListedFrom.AddYears(-3)), Worker(false, null));
        var onlyRemovedLink = await SiteWithRemovedLinkAsync(Worker(true, ListedFrom.AddYears(-3)));

        var listed = await _db.Sites.WhereListed(ListedFrom).Select(s => s.Id).ToListAsync();
        var notListed = await _db.Sites.WhereNotListed(ListedFrom).Select(s => s.Id).ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.EquivalentTo(new[]
            {
                active, recent, boundary, noDate, minValue, noWorker, mixed, onlyRemovedLink
            }), "resigned 5 years - 1 day, exactly 5 years, no date, no worker or a listed co-worker: listed");
            Assert.That(notListed, Is.EqualTo(new[] { hidden }), "resigned 5 years + 1 day ago: hidden");
        });
    }

    [Test]
    public async Task Workers_HidesOnlyThoseResignedMoreThanFiveYearsAgo()
    {
        var workers = new[]
        {
            Worker(false, ListedFrom.AddYears(-10)), Worker(true, ListedFrom.AddDays(-1)),
            Worker(true, ListedFrom), Worker(true, ListedFrom.AddDays(1)), Worker(true, null),
            Worker(true, DateTime.MinValue)
        };
        _db.Workers.AddRange(workers);
        await _db.SaveChangesAsync();

        var notListed = await _db.Workers.WhereNotListed(ListedFrom).Select(w => w.MicrotingUid).ToListAsync();

        Assert.That(notListed, Is.EqualTo(new[] { workers[1].MicrotingUid }));
    }

    [Test]
    public void WorkersIndex_LeavesOutHiddenWorkers()
    {
        var workers = new List<WorkerDto> { new() { WorkerUId = 1 }, new() { WorkerUId = 2 } };

        var listed = WorkersService.ListedOnly(workers, new HashSet<int> { 2 });

        Assert.That(listed.Select(w => w.WorkerUId), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void DeployTo_LeavesOutHiddenSites_UnlessTheEformIsDeployedThere()
    {
        var sites = new List<SiteNameDto> { new() { SiteUId = 1 }, new() { SiteUId = 2 }, new() { SiteUId = 3 } };

        var listed = EFormService.DeployToSites(sites, new HashSet<int> { 2, 3 }, new[] { 3 });

        Assert.That(listed.Select(s => s.SiteUId), Is.EqualTo(new[] { 1, 3 }),
            "a hidden site the eForm is deployed to stays, so saving the dialog does not retract it");
    }

    private int _nextUid = 1000;

    private Worker Worker(bool resigned, DateTime? resignedAt) => new()
    {
        MicrotingUid = _nextUid++, FirstName = "W", LastName = "W", Resigned = resigned, ResignedAtDate = resignedAt,
        WorkflowState = Constants.WorkflowStates.Created
    };

    private Task<int> SiteAsync(params Worker[] workers) => SiteAsync(workers, []);

    /// <summary>A site whose only link to <paramref name="worker"/> is removed: it has no live worker.</summary>
    private Task<int> SiteWithRemovedLinkAsync(Worker worker) => SiteAsync([], [worker]);

    private async Task<int> SiteAsync(Worker[] linked, Worker[] unlinked)
    {
        var site = new Site
        {
            Name = $"Site {_nextUid}", MicrotingUid = _nextUid++, WorkflowState = Constants.WorkflowStates.Created
        };
        _db.Sites.Add(site);
        _db.SiteWorkers.AddRange(linked.Select(w => Link(site, w, Constants.WorkflowStates.Created)));
        _db.SiteWorkers.AddRange(unlinked.Select(w => Link(site, w, Constants.WorkflowStates.Removed)));
        await _db.SaveChangesAsync();
        return site.Id;
    }

    private SiteWorker Link(Site site, Worker worker, string workflowState) => new()
    {
        Site = site, Worker = worker, MicrotingUid = _nextUid++, WorkflowState = workflowState
    };
}
