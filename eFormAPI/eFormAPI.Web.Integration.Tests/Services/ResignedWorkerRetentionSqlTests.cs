// Copyright (c) 2007 - 2027 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using System;
using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Infrastructure.Helpers;
using Microsoft.EntityFrameworkCore;
using Microting.eForm.Infrastructure;
using Microting.eForm.Infrastructure.Constants;
using Microting.eForm.Infrastructure.Data.Entities;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services;

/// <summary>
/// The five-year rule for resigned workers on MariaDB: the site and worker queries of
/// <see cref="ResignedWorkerRetention"/> translate to SQL and give the same answer as the rule. One worker resigned
/// 5 years + 1 day ago is hidden; 5 years - 1 day, exactly 5 years and no date (null or DateTime.MinValue) are listed.
/// </summary>
[TestFixture]
public class ResignedWorkerRetentionSqlTests
{
    private static readonly string ConnectionString =
        ShiftedLookupIdsSdkDatabase.ConnectionStringFor("eform-5y-retention-tests");

    private MicrotingDbContext _db;
    private int _nextUid = 5000;

    [OneTimeSetUp]
    public Task CreateSdkDatabase() => ShiftedLookupIdsSdkDatabase.CreateAsync(ConnectionString);

    [SetUp]
    public void Setup() => _db = ShiftedLookupIdsSdkDatabase.Open(ConnectionString);

    [TearDown]
    public async Task TearDown() => await _db.DisposeAsync();

    [Test]
    public async Task SitesAndWorkers_HideOnlyThoseResignedMoreThanFiveYearsAgo()
    {
        var listedFrom = ResignedWorkerRetention.ListedFrom();
        var hidden = await SiteAsync(true, listedFrom.AddDays(-1));
        var listed = new[]
        {
            await SiteAsync(false, null), await SiteAsync(true, listedFrom.AddDays(1)),
            await SiteAsync(true, listedFrom), await SiteAsync(true, null), await SiteAsync(true, DateTime.MinValue)
        };
        var ours = listed.Append(hidden).Select(x => x.SiteId).ToList();

        var listedSites = await _db.Sites.Where(s => ours.Contains(s.Id)).WhereListed(listedFrom)
            .Select(s => s.Id).ToListAsync();
        var hiddenSites = await _db.Sites.Where(s => ours.Contains(s.Id)).WhereNotListed(listedFrom)
            .Select(s => s.Id).ToListAsync();
        var hiddenWorkers = await _db.Workers.WhereNotListed(listedFrom).Select(w => w.Id).ToListAsync();

        Assert.Multiple(() =>
        {
            Assert.That(listedSites, Is.EquivalentTo(listed.Select(x => x.SiteId)));
            Assert.That(hiddenSites, Is.EqualTo(new[] { hidden.SiteId }));
            Assert.That(hiddenWorkers, Does.Contain(hidden.WorkerId));
            Assert.That(hiddenWorkers.Intersect(listed.Select(x => x.WorkerId)), Is.Empty);
        });
    }

    private async Task<(int SiteId, int WorkerId)> SiteAsync(bool resigned, DateTime? resignedAt)
    {
        var worker = new Worker
        {
            MicrotingUid = _nextUid++, FirstName = "Retention", LastName = "Test", Resigned = resigned,
            ResignedAtDate = resignedAt, WorkflowState = Constants.WorkflowStates.Created
        };
        var site = new Site
        {
            Name = $"Retention {_nextUid}", MicrotingUid = _nextUid++,
            LanguageId = ShiftedLookupIdsSdkDatabase.DanishLanguageId, WorkflowState = Constants.WorkflowStates.Created
        };
        _db.Workers.Add(worker);
        _db.Sites.Add(site);
        _db.SiteWorkers.Add(new SiteWorker
        {
            Site = site, Worker = worker, MicrotingUid = _nextUid++, WorkflowState = Constants.WorkflowStates.Created
        });
        await _db.SaveChangesAsync();
        return (site.Id, worker.Id);
    }
}
