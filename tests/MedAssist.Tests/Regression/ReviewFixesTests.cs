using MedAssist.Core.Clinics;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;
using MedAssist.Data;
using MedAssist.Data.Repositories;
using MedAssist.Vision.Recognition;

namespace MedAssist.Tests.Regression;

/// <summary>Регрессии для находок ревью ядра, данных и распознавания.</summary>
public sealed class ReviewFixesTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"medassist-review-{Guid.NewGuid():N}.db3");
    private MedAssistDatabase _db = null!;

    public async Task InitializeAsync()
    {
        _db = new MedAssistDatabase(_path, "test-key");
        await _db.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        File.Delete(_path);
    }

    [Fact]
    public void UnclosedThinkBlock_IsNotParsedAsResult()
    {
        const string raw = "<think>Формат: {\"date\":null,\"items\":[{\"name\":\"Гемоглобин\",\"value\":0.0,\"unit\":\"г/л\",\"confidence\":0.0}]}. Читаю";
        Assert.Throws<RecognitionException>(() => LabRecognitionResponseParser.Parse(raw));
    }

    [Fact]
    public void SecondInstanceOnSameFile_IsRejected()
    {
        Assert.Throws<InvalidOperationException>(() => new MedAssistDatabase(_path, "wrong-key"));
    }

    [Fact]
    public async Task DisposedDatabase_ThrowsOnUse()
    {
        string path = Path.Combine(Path.GetTempPath(), $"medassist-disposed-{Guid.NewGuid():N}.db3");
        var db = new MedAssistDatabase(path, "k");
        await db.InitializeAsync();
        await db.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => new MemberRepository(db).GetAllAsync());
        File.Delete(path);
    }

    [Fact]
    public async Task OnlyOnePrimaryProfile()
    {
        var repo = new MemberRepository(_db);
        var a = MemberProfile.CreateNew("A", Sex.Male) with { IsPrimary = true };
        var b = MemberProfile.CreateNew("B", Sex.Female) with { IsPrimary = true };
        await repo.UpsertAsync(a);
        await repo.UpsertAsync(b);
        var all = await repo.GetAllAsync();
        Assert.Single(all, m => m.IsPrimary);
        Assert.Equal("B", all.Single(m => m.IsPrimary).Name);
    }

    [Fact]
    public async Task EnsurePrimary_ConcurrentCalls_CreateOneProfile()
    {
        var repo = new MemberRepository(_db);
        await Task.WhenAll(repo.EnsurePrimaryAsync("Я", Sex.Male), repo.EnsurePrimaryAsync("Я", Sex.Male));
        Assert.Single(await repo.GetAllAsync());
    }

    [Fact]
    public async Task EnsurePrimary_AfterPrimaryDeleted_PromotesRemaining()
    {
        var repo = new MemberRepository(_db);
        var primary = await repo.EnsurePrimaryAsync("Я", Sex.Male);
        await repo.UpsertAsync(MemberProfile.CreateNew("Мама", Sex.Female));
        await repo.DeleteAsync(primary.Id);
        var promoted = await repo.EnsurePrimaryAsync("Я", Sex.Male);
        Assert.True(promoted.IsPrimary);
        Assert.Equal("Мама", promoted.Name);
    }

    [Fact]
    public async Task DeletingEvent_ClearsLabResultLink()
    {
        var member = await new MemberRepository(_db).EnsurePrimaryAsync("Я", Sex.Male);
        var ev = new MedEvent(Guid.NewGuid(), member.Id, DateTime.Now, MedEventKind.LabResult, "Анализ", "");
        await new MedEventRepository(_db).UpsertAsync(ev);
        var labs = new LabResultRepository(_db);
        await labs.AddRangeAsync([new LabResult(Guid.NewGuid(), member.Id, new DateOnly(2026, 1, 1), "HGB", 140m, "г/л", ev.Id)]);
        await new MedEventRepository(_db).DeleteAsync(ev.Id);
        Assert.Null((await labs.GetForMemberAsync(member.Id)).Single().EventId);
    }

    [Fact]
    public async Task ClinicCache_EmptySave_KeepsData_AndReturnsUtc()
    {
        var repo = new ClinicCacheRepository(_db);
        var clinic = new Clinic(1, "node", "Поликлиника", ClinicKind.Clinic, 55.75, 37.61, null, null, null, null, []);
        await repo.SaveAsync([clinic], 55.75, 37.61);
        await repo.SaveAsync([], 55.75, 37.61);
        Assert.Single(await repo.GetNearAsync(55.75, 37.61, 1));
        Assert.Equal(DateTimeKind.Utc, (await repo.GetLastFetchedAtAsync())!.Value.Kind);
    }

    [Fact]
    public void OverpassRemark_IsError()
    {
        const string json = "{\"version\":0.6,\"elements\":[],\"remark\":\"runtime error: Query timed out\"}";
        Assert.Throws<ClinicSearchException>(() => OverpassParser.Parse(json));
    }

    [Fact]
    public void OverpassClient_RejectsBadEndpoint()
    {
        Assert.Throws<ArgumentException>(() => new OverpassClient(new HttpClient(), "not-a-url"));
    }

    [Fact]
    public void AgeYears_Feb29_CountsFullYears()
    {
        Assert.Equal(17, LabInterpreter.AgeYears(new DateOnly(2008, 2, 29), new DateOnly(2026, 2, 28)));
        Assert.Equal(18, LabInterpreter.AgeYears(new DateOnly(2008, 2, 29), new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public async Task EventWithLabResults_SavedTogether()
    {
        var member = await new MemberRepository(_db).EnsurePrimaryAsync("Я", Sex.Male);
        var ev = new MedEvent(Guid.NewGuid(), member.Id, DateTime.Now, MedEventKind.LabResult, "Анализы", "");
        var result = new LabResult(Guid.NewGuid(), member.Id, new DateOnly(2026, 1, 1), "CRP", 0m, "мг/л", ev.Id);
        await new MedEventRepository(_db).AddWithLabResultsAsync(ev, [result]);
        Assert.Single(await new MedEventRepository(_db).GetTimelineAsync(member.Id));
        Assert.Equal(0m, (await new LabResultRepository(_db).GetForMemberAsync(member.Id)).Single().Value);
    }

    [Fact]
    public async Task EventWithAttachments_SavedTogether()
    {
        var member = await new MemberRepository(_db).EnsurePrimaryAsync("Я", Sex.Male);
        var ev = new MedEvent(Guid.NewGuid(), member.Id, DateTime.Now, MedEventKind.Visit, "Приём", "");
        var attachment = new Attachment(Guid.NewGuid(), ev.Id, "a.pdf", "application/pdf", "x", 10);
        await new MedEventRepository(_db).UpsertWithAttachmentsAsync(ev, [attachment]);
        Assert.Single(await new AttachmentRepository(_db).GetForEventAsync(ev.Id));
    }

    [Fact]
    public async Task PrescriptionWithEvent_ShareId()
    {
        var member = await new MemberRepository(_db).EnsurePrimaryAsync("Я", Sex.Male);
        var id = Guid.NewGuid();
        var prescription = new SavedPrescription(id, member.Id, DateTime.Now, ["Ибупрофен 1 таб."], new DateOnly(2026, 1, 1), false);
        var ev = new MedEvent(id, member.Id, DateTime.Now, MedEventKind.Prescription, "Рецепт", "");
        var repo = new PrescriptionRepository(_db);
        await repo.AddWithEventAsync(prescription, ev);
        Assert.NotNull(await repo.GetAsync(id));
        Assert.Equal(id, (await new MedEventRepository(_db).GetTimelineAsync(member.Id)).Single().Id);
    }
}
