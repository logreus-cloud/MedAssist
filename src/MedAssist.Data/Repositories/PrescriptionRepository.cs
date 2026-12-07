using MedAssist.Core.MedBook;
using MedAssist.Data.Rows;

namespace MedAssist.Data.Repositories;

public sealed class PrescriptionRepository
{
    private readonly MedAssistDatabase _db;

    public PrescriptionRepository(MedAssistDatabase db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    public async Task<IReadOnlyList<SavedPrescription>> GetForMemberAsync(Guid memberId)
    {
        string key = memberId.ToString("D");
        var rows = await _db.Connection.Table<PrescriptionRow>()
            .Where(p => p.MemberId == key)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        return rows.Select(static r => r.ToModel()).ToArray();
    }

    public async Task AddAsync(SavedPrescription prescription)
    {
        ArgumentNullException.ThrowIfNull(prescription);
        await _db.Connection.InsertOrReplaceAsync(PrescriptionRow.FromModel(prescription));
    }

    public async Task UpdateRemindersAsync(Guid id, bool enabled)
    {
        await _db.Connection.ExecuteAsync(
            "UPDATE prescriptions SET RemindersEnabled = ? WHERE Id = ?",
            enabled ? 1 : 0,
            id.ToString("D"));
    }

    /// <summary>Рецепт и запись медкнижки одной транзакцией.</summary>
    public async Task AddWithEventAsync(SavedPrescription prescription, MedEvent medEvent)
    {
        ArgumentNullException.ThrowIfNull(prescription);
        ArgumentNullException.ThrowIfNull(medEvent);
        var prescriptionRow = PrescriptionRow.FromModel(prescription);
        var eventRow = MedEventRow.FromModel(medEvent);
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            conn.InsertOrReplace(prescriptionRow);
            conn.InsertOrReplace(eventRow);
        });
    }

    public async Task<SavedPrescription?> GetAsync(Guid id)
    {
        var row = await _db.Connection.FindAsync<PrescriptionRow>(id.ToString("D"));
        return row?.ToModel();
    }

    public async Task DeleteAsync(Guid id)
    {
        await _db.Connection.DeleteAsync<PrescriptionRow>(id.ToString("D"));
    }
}
