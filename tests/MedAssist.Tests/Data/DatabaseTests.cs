using MedAssist.Core.Clinics;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;
using MedAssist.Data;
using MedAssist.Data.Repositories;
using SQLite;
using Xunit;

namespace MedAssist.Tests.Data;

public sealed class DatabaseTests : IDisposable
{
    private const string TestKey = "test-key";
    private readonly List<string> _tempFiles = [];

    [Fact]
    public void Constructor_EmptyKey_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new MedAssistDatabase(NewDbPath(), " "));
    }

    [Fact]
    public async Task InitializeAsync_IsIdempotent()
    {
        await using var db = await CreateInitializedDbAsync();
        await db.InitializeAsync();
    }

    [Fact]
    public async Task Repositories_CrudAndMemberCascadeDeleteWork()
    {
        await using var db = await CreateInitializedDbAsync();
        var members = new MemberRepository(db);
        var events = new MedEventRepository(db);
        var attachments = new AttachmentRepository(db);
        var labs = new LabResultRepository(db);
        var prescriptions = new PrescriptionRepository(db);

        var primary = await members.EnsurePrimaryAsync("Я", Sex.Female);
        Assert.True(primary.IsPrimary);
        Assert.Equal(primary.Id, (await members.EnsurePrimaryAsync("Другой", Sex.Male)).Id);

        var other = MemberProfile.CreateNew("Анна", Sex.Female) with
        {
            BirthDate = new DateOnly(1995, 6, 10),
            BloodGroup = BloodGroup.A_Pos,
            Allergies = "Пенициллин",
        };
        await members.UpsertAsync(other);

        var allMembers = await members.GetAllAsync();
        Assert.Equal([primary.Id, other.Id], allMembers.Select(m => m.Id).ToArray());
        Assert.Equal("Пенициллин", (await members.GetAsync(other.Id))!.Allergies);

        var olderEvent = new MedEvent(Guid.NewGuid(), other.Id, new DateTime(2026, 1, 10), MedEventKind.Visit, "Терапевт", "Осмотр");
        var newerEvent = new MedEvent(Guid.NewGuid(), other.Id, new DateTime(2026, 2, 10), MedEventKind.LabResult, "Анализ крови", "Плановый");
        await events.UpsertAsync(olderEvent);
        await events.UpsertAsync(newerEvent);

        var timeline = await events.GetTimelineAsync(other.Id);
        Assert.Equal([newerEvent.Id, olderEvent.Id], timeline.Select(e => e.Id).ToArray());

        var att1 = new Attachment(Guid.NewGuid(), newerEvent.Id, "scan.jpg", "image/jpeg", "/tmp/scan.jpg", 1024);
        var att2 = new Attachment(Guid.NewGuid(), olderEvent.Id, "note.pdf", "application/pdf", "/tmp/note.pdf", 2048);
        await attachments.AddAsync(att1);
        await attachments.AddAsync(att2);
        Assert.Single(await attachments.GetForEventAsync(newerEvent.Id));

        string? deletedPath = await attachments.DeleteAsync(att1.Id);
        Assert.Equal("/tmp/scan.jpg", deletedPath);
        Assert.Empty(await attachments.GetForEventAsync(newerEvent.Id));

        var lab1 = new LabResult(Guid.NewGuid(), other.Id, new DateOnly(2026, 2, 1), "HGB", 132.5m, "г/л", newerEvent.Id);
        var lab2 = new LabResult(Guid.NewGuid(), other.Id, new DateOnly(2026, 1, 1), "HGB", 128.0m, "г/л", null);
        await labs.AddRangeAsync([lab1, lab2]);

        var history = await labs.GetHistoryAsync(other.Id, "hgb");
        Assert.Equal([128.0m, 132.5m], history.Select(r => r.Value).ToArray());
        Assert.Equal(2, (await labs.GetForMemberAsync(other.Id)).Count);

        var rx = new SavedPrescription(Guid.NewGuid(), other.Id, new DateTime(2026, 2, 5), ["Ибупрофен 1 таб. 2 р/д 5 дней"], new DateOnly(2026, 2, 5), false);
        await prescriptions.AddAsync(rx);
        await prescriptions.UpdateRemindersAsync(rx.Id, true);
        var savedRx = Assert.Single(await prescriptions.GetForMemberAsync(other.Id));
        Assert.True(savedRx.RemindersEnabled);
        Assert.Equal(rx.Lines, savedRx.Lines);

        await members.DeleteAsync(other.Id);
        Assert.Null(await members.GetAsync(other.Id));
        Assert.Empty(await events.GetTimelineAsync(other.Id));
        Assert.Empty(await attachments.GetForEventAsync(olderEvent.Id));
        Assert.Empty(await labs.GetForMemberAsync(other.Id));
        Assert.Empty(await prescriptions.GetForMemberAsync(other.Id));
    }

    [Fact]
    public async Task MedEventRepository_DeleteCascadesAttachments()
    {
        await using var db = await CreateInitializedDbAsync();
        var events = new MedEventRepository(db);
        var attachments = new AttachmentRepository(db);

        var memberId = Guid.NewGuid();
        var ev = new MedEvent(Guid.NewGuid(), memberId, DateTime.UtcNow, MedEventKind.Note, "Заметка", "Текст");
        var att = new Attachment(Guid.NewGuid(), ev.Id, "file.png", "image/png", "/tmp/file.png", 512);
        await events.UpsertAsync(ev);
        await attachments.AddAsync(att);

        await events.DeleteAsync(ev.Id);

        Assert.Empty(await events.GetTimelineAsync(memberId));
        Assert.Empty(await attachments.GetForEventAsync(ev.Id));
    }

    [Fact]
    public async Task ClinicCacheRepository_ReplacesAndFiltersByDistance()
    {
        await using var db = await CreateInitializedDbAsync();
        var cache = new ClinicCacheRepository(db);

        Assert.Null(await cache.GetLastFetchedAtAsync());

        var near = new Clinic(1, "node", "Ближняя", ClinicKind.Clinic, 55.7558, 37.6173, "Москва", null, null, null, ["general"]);
        var far = new Clinic(2, "way", "Дальняя", ClinicKind.Hospital, 59.9343, 30.3351, "СПб", null, null, null, ["surgery"]);
        await cache.SaveAsync([near, far], 55.7558, 37.6173);

        Assert.NotNull(await cache.GetLastFetchedAtAsync());
        var nearOnly = await cache.GetNearAsync(55.7558, 37.6173, 5.0);
        Assert.Single(nearOnly);
        Assert.Equal("Ближняя", nearOnly[0].Name);

        await cache.SaveAsync([far], 59.9343, 30.3351);
        Assert.Empty(await cache.GetNearAsync(55.7558, 37.6173, 5.0));
    }

    [Fact]
    public async Task OpeningWithWrongKey_ThrowsOnFirstQuery()
    {
        string path = NewDbPath();
        await using (var db = new MedAssistDatabase(path, TestKey))
        {
            await db.InitializeAsync();
            await new MemberRepository(db).EnsurePrimaryAsync("Я", Sex.Male);
        }

        await using var wrongKeyDb = new MedAssistDatabase(path, "wrong-key");
        await Assert.ThrowsAsync<SQLiteException>(async () => await new MemberRepository(wrongKeyDb).GetAllAsync());
    }

    public void Dispose()
    {
        foreach (string path in _tempFiles)
        {
            TryDelete(path);
            TryDelete(path + "-wal");
            TryDelete(path + "-shm");
            TryDelete(path + "-journal");
        }
    }

    private async Task<MedAssistDatabase> CreateInitializedDbAsync()
    {
        var db = new MedAssistDatabase(NewDbPath(), TestKey);
        await db.InitializeAsync();
        return db;
    }

    private string NewDbPath()
    {
        string path = Path.Combine(Path.GetTempPath(), $"medassist-test-{Guid.NewGuid():N}.db");
        _tempFiles.Add(path);
        return path;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
