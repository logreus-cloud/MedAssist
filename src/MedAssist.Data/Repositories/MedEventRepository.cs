using MedAssist.Core.MedBook;
using MedAssist.Data.Rows;

namespace MedAssist.Data.Repositories;

public sealed class MedEventRepository
{
    private readonly MedAssistDatabase _db;

    public MedEventRepository(MedAssistDatabase db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    public async Task<IReadOnlyList<MedEvent>> GetTimelineAsync(Guid memberId)
    {
        string key = memberId.ToString("D");
        var rows = await _db.Connection.Table<MedEventRow>()
            .Where(e => e.MemberId == key)
            .OrderByDescending(e => e.At)
            .ToListAsync();
        return rows.Select(static r => r.ToModel()).ToArray();
    }

    public async Task UpsertAsync(MedEvent medEvent)
    {
        ArgumentNullException.ThrowIfNull(medEvent);
        await _db.Connection.InsertOrReplaceAsync(MedEventRow.FromModel(medEvent));
    }

    /// <summary>Событие и результаты анализов одной транзакцией: либо всё, либо ничего.</summary>
    public async Task AddWithLabResultsAsync(MedEvent medEvent, IReadOnlyList<LabResult> results)
    {
        ArgumentNullException.ThrowIfNull(medEvent);
        ArgumentNullException.ThrowIfNull(results);
        var eventRow = MedEventRow.FromModel(medEvent);
        var resultRows = results.Select(LabResultRow.FromModel).ToArray();
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            conn.InsertOrReplace(eventRow);
            foreach (var row in resultRows)
                conn.InsertOrReplace(row);
        });
    }

    /// <summary>Событие и новые вложения одной транзакцией.</summary>
    public async Task UpsertWithAttachmentsAsync(MedEvent medEvent, IReadOnlyList<Attachment> newAttachments)
    {
        ArgumentNullException.ThrowIfNull(medEvent);
        ArgumentNullException.ThrowIfNull(newAttachments);
        var eventRow = MedEventRow.FromModel(medEvent);
        var attachmentRows = newAttachments.Select(AttachmentRow.FromModel).ToArray();
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            conn.InsertOrReplace(eventRow);
            foreach (var row in attachmentRows)
                conn.InsertOrReplace(row);
        });
    }

    public async Task DeleteAsync(Guid id)
    {
        string eventId = id.ToString("D");
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM attachments WHERE EventId = ?", eventId);
            conn.Execute("UPDATE lab_results SET EventId = NULL WHERE EventId = ?", eventId);
            conn.Execute("DELETE FROM med_events WHERE Id = ?", eventId);
        });
    }
}
