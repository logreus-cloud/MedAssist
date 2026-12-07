using MedAssist.Core.MedBook;
using MedAssist.Data.Rows;

namespace MedAssist.Data.Repositories;

public sealed class AttachmentRepository
{
    private readonly MedAssistDatabase _db;

    public AttachmentRepository(MedAssistDatabase db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    public async Task<IReadOnlyList<Attachment>> GetForEventAsync(Guid eventId)
    {
        string key = eventId.ToString("D");
        var rows = await _db.Connection.Table<AttachmentRow>()
            .Where(a => a.EventId == key)
            .ToListAsync();
        return rows.Select(static r => r.ToModel()).ToArray();
    }

    public async Task AddAsync(Attachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        await _db.Connection.InsertOrReplaceAsync(AttachmentRow.FromModel(attachment));
    }

    public async Task<string?> DeleteAsync(Guid id)
    {
        string key = id.ToString("D");
        var row = await _db.Connection.FindAsync<AttachmentRow>(key);
        if (row is null)
        {
            return null;
        }

        await _db.Connection.DeleteAsync<AttachmentRow>(key);
        return row.StoredPath;
    }
}
