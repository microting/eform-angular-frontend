using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Abstractions.Eforms;
using eFormAPI.Web.Infrastructure.Models.ReportEformCase;
using eFormAPI.Web.Services;
using eFormCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microting.eForm.Infrastructure;
using Microting.eForm.Infrastructure.Constants;
using Microting.eForm.Infrastructure.Data.Entities;
using Microting.eForm.Infrastructure.Factories;
using Microting.eForm.Infrastructure.Helpers;
using Settings = Microting.eForm.Dto.Settings;
using Microting.eFormApi.BasePn.Abstractions;
using NSubstitute;
using NUnit.Framework;

namespace eFormAPI.Web.Integration.Tests.Services;

/// <summary>
/// Field frequencies (SDK 11.0.3): a round's case can leave fields out. Those fields are recorded in
/// CaseExcludedFields and have no FieldValue. The case report must give such a field its own
/// "Ikke i denne runde" cell, so the later answers stay under their own headers. Every other case
/// must report exactly as before, including the old shift when a FieldValue is missing for another reason.
/// </summary>
[TestFixture]
public class EformCaseReportServiceLeftOutFieldsTests
{
    // The suite's SDK tests use 127.0.0.1:3306 (the CI MariaDB). EFORM_TEST_DB_PORT points this
    // fixture at another server, e.g. a local throwaway container.
    private static readonly string ConnectionString =
        $"Server = 127.0.0.1; port = {Environment.GetEnvironmentVariable("EFORM_TEST_DB_PORT") ?? "3306"}; " +
        "Database = eform-case-report-left-out-tests; user = root; password = secretpassword; Convert Zero Datetime = true;";

    private const string TemplateXml = @"<?xml version='1.0' encoding='UTF-8'?>
<Main>
    <Id>1</Id>
    <Repeated>0</Repeated>
    <Label>LeftOutReport</Label>
    <StartDate>2017-07-07</StartDate>
    <EndDate>2037-07-07</EndDate>
    <Language>da</Language>
    <MultiApproval>false</MultiApproval>
    <FastNavigation>false</FastNavigation>
    <Review>false</Review>
    <Summary>false</Summary>
    <DisplayOrder>0</DisplayOrder>
    <ElementList>
        <Element type='DataElement'>
            <Id>2</Id>
            <Label>LeftOutReportElement</Label>
            <Description><![CDATA[]]></Description>
            <DisplayOrder>0</DisplayOrder>
            <ReviewEnabled>false</ReviewEnabled>
            <ManualSync>false</ManualSync>
            <ExtraFieldsEnabled>false</ExtraFieldsEnabled>
            <DoneButtonDisabled>false</DoneButtonDisabled>
            <ApprovalEnabled>false</ApprovalEnabled>
            <DataItemList>
                <DataItem type='Text'><Id>11</Id><Label>FieldA</Label><Description><![CDATA[]]></Description><DisplayOrder>0</DisplayOrder><Multi>0</Multi><GeolocationEnabled>false</GeolocationEnabled><Split>false</Split><Value /><ReadOnly>false</ReadOnly><Mandatory>false</Mandatory><Color>e8eaf6</Color><MaxLength>255</MaxLength></DataItem>
                <DataItem type='Text'><Id>12</Id><Label>FieldB</Label><Description><![CDATA[]]></Description><DisplayOrder>1</DisplayOrder><Multi>0</Multi><GeolocationEnabled>false</GeolocationEnabled><Split>false</Split><Value /><ReadOnly>false</ReadOnly><Mandatory>false</Mandatory><Color>e8eaf6</Color><MaxLength>255</MaxLength></DataItem>
                <DataItem type='Text'><Id>13</Id><Label>FieldC</Label><Description><![CDATA[]]></Description><DisplayOrder>2</DisplayOrder><Multi>0</Multi><GeolocationEnabled>false</GeolocationEnabled><Split>false</Split><Value /><ReadOnly>false</ReadOnly><Mandatory>false</Mandatory><Color>e8eaf6</Color><MaxLength>255</MaxLength></DataItem>
            </DataItemList>
        </Element>
    </ElementList>
</Main>";

    private Core _core;
    private MicrotingDbContext _db;
    private EformCaseReportService _service;
    private int _templateId;
    private int _workerId;
    private int _fieldA, _fieldB, _fieldC;

    [OneTimeSetUp]
    public async Task CreateSdkDatabase()
    {
        await using (var db = new MicrotingDbContextFactory().CreateDbContext(new[] { ConnectionString }))
        {
            await db.Database.EnsureDeletedAsync();
        }

        // The SqlController constructor migrates, seeds settings defaults, field types and languages.
        var sql = new SqlController(new DbContextHelper(ConnectionString));
        await sql.SettingUpdate(Settings.token, "abc1234567890abc1234567890abcdef");
        await sql.SettingUpdate(Settings.firstRunDone, "true");
        await sql.SettingUpdate(Settings.knownSitesDone, "true");
        await sql.SettingUpdate(Settings.comAddressNewApi, "none");

        _core = new Core();
        await _core.StartSqlOnly(ConnectionString);
    }

    [OneTimeTearDown]
    public async Task StopCore() => await _core.Close();

    [SetUp]
    public async Task Setup()
    {
        _db = new MicrotingDbContextFactory().CreateDbContext(new[] { ConnectionString });
        var danish = await _db.Languages.AsNoTracking().FirstAsync(x => x.LanguageCode == "da");

        var mainElement = await _core.TemplateFromXml(TemplateXml);
        _templateId = await _core.TemplateCreate(mainElement);
        var fieldIds = await _db.Fields
            .Where(x => x.CheckList.ParentId == _templateId)
            .OrderBy(x => x.DisplayIndex)
            .Select(x => x.Id)
            .ToListAsync();
        Assert.That(fieldIds, Has.Count.EqualTo(3));
        (_fieldA, _fieldB, _fieldC) = (fieldIds[0], fieldIds[1], fieldIds[2]);

        var worker = new Worker { FirstName = "Test", LastName = "Worker", MicrotingUid = 4242 };
        await worker.Create(_db);
        _workerId = worker.Id;

        var coreHelper = Substitute.For<IEFormCoreService>();
        coreHelper.GetCore().Returns(_core);
        var userService = Substitute.For<IUserService>();
        userService.GetCurrentUserLanguage().Returns(danish);
        userService.GetCurrentUserTimeZoneInfo().Returns(TimeZoneInfo.Utc);

        _service = new EformCaseReportService(
            coreHelper,
            userService,
            Substitute.For<ILocalizationService>(),
            Substitute.For<ILogger<EformCaseReportService>>(),
            Substitute.For<IWordService>());
    }

    [TearDown]
    public async Task TearDown()
    {
        // Each test gets its own template; drop this one's cases so they never reach another test's report.
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM CaseExcludedFields");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM FieldValues");
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM Cases");
        await _db.DisposeAsync();
    }

    /// <summary>Stores a done case with one Text answer per given field (null = no FieldValue row).</summary>
    private async Task<int> CreateCase(DateTime doneAt, params (int FieldId, string Value)[] answers)
    {
        var caseEntity = new Case
        {
            CheckListId = _templateId,
            WorkerId = _workerId,
            DoneAt = doneAt,
            Status = 100,
            Type = "check_list"
        };
        await caseEntity.Create(_db);

        foreach (var (fieldId, value) in answers)
        {
            await new FieldValue
            {
                CaseId = caseEntity.Id,
                FieldId = fieldId,
                CheckListId = _templateId,
                WorkerId = _workerId,
                DoneAt = doneAt,
                Value = value
            }.Create(_db);
        }

        return caseEntity.Id;
    }

    private async Task LeaveOut(int caseId, int fieldId, bool removed = false)
    {
        var excluded = new CaseExcludedField { CaseId = caseId, FieldId = fieldId };
        await excluded.Create(_db);
        if (removed)
        {
            await excluded.Delete(_db);
        }
    }

    private async Task<List<ReportEformCaseModel>> Report()
    {
        var result = await _service.GetReportEformCases(new EFormCaseReportRequest { TemplateId = _templateId });
        Assert.That(result.Success, Is.True, result.Message);
        Assert.That(result.Model.ItemHeaders.Select(x => x.Key), Is.EqualTo(new[] { _fieldA, _fieldB, _fieldC }));
        return result.Model.Items;
    }

    [Test]
    public async Task LeftOutFieldInTheMiddle_GetsItsOwnCell_AndLaterCellsStayUnderTheirHeaders()
    {
        var caseId = await CreateCase(new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc),
            (_fieldA, "a1"), (_fieldC, "c1"));
        await LeaveOut(caseId, _fieldB);

        var items = await Report();

        Assert.That(items.Single().CaseFields,
            Is.EqualTo(new[] { "a1", EformCaseReportService.NotInThisRound, "c1" }));
        Assert.That(EformCaseReportService.NotInThisRound, Is.EqualTo("Ikke i denne runde"));
    }

    [Test]
    public async Task CaseWithoutExcludedFields_ReportsExactlyAsBefore()
    {
        await CreateCase(new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc),
            (_fieldA, "a2"), (_fieldB, "b2"), (_fieldC, "c2"));
        // A missing FieldValue that is not recorded as left out keeps today's behaviour: no cell.
        await CreateCase(new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc),
            (_fieldA, "a3"), (_fieldC, "c3"));

        var items = await Report();

        Assert.That(items.Select(x => x.CaseFields), Is.EqualTo(new[]
        {
            new List<string> { "a2", "b2", "c2" },
            new List<string> { "a3", "c3" }
        }));
    }

    [Test]
    public async Task ExclusionsOnlyApplyToTheirOwnLiveCase()
    {
        var leftOut = await CreateCase(new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc),
            (_fieldA, "a4"), (_fieldC, "c4"));
        await LeaveOut(leftOut, _fieldB);
        // Same field missing in another case, not left out there: unchanged.
        await CreateCase(new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc),
            (_fieldA, "a5"), (_fieldC, "c5"));
        // A removed exclusion row no longer counts.
        var removedExclusion = await CreateCase(new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc),
            (_fieldA, "a6"), (_fieldC, "c6"));
        await LeaveOut(removedExclusion, _fieldB, removed: true);

        var items = await Report();

        Assert.That(items.Select(x => x.CaseFields), Is.EqualTo(new[]
        {
            new List<string> { "a4", EformCaseReportService.NotInThisRound, "c4" },
            new List<string> { "a5", "c5" },
            new List<string> { "a6", "c6" }
        }));
    }
}
