using MedAssist.Core.MedBook;
using MedAssist.Data.Rows;

namespace MedAssist.Data.Repositories;

public sealed class LabResultRepository
{
    private readonly MedAssistDatabase _db;

    public LabResultRepository(MedAssistDatabase db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    public async Task<IReadOnlyList<LabResult>> GetForMemberAsync(Guid memberId)
    {
        string key = memberId.ToString("D");
        var rows = await _db.Connection.Table<LabResultRow>()
            .Where(r => r.MemberId == key)
            .OrderByDescending(r => r.Date)
            .ToListAsync();
        return rows.Select(static r => r.ToModel()).ToArray();
    }

    public async Task<IReadOnlyList<LabResult>> GetHistoryAsync(Guid memberId, string indicatorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indicatorCode);

        string key = memberId.ToString("D");
        string code = indicatorCode.Trim();
        var rows = await _db.Connection.Table<LabResultRow>()
            .Where(r => r.MemberId == key)
            .OrderBy(r => r.Date)
            .ToListAsync();
        return rows
            .Where(r => string.Equals(r.IndicatorCode, code, StringComparison.OrdinalIgnoreCase))
            .Select(static r => r.ToModel())
            .ToArray();
    }

    public async Task AddRangeAsync(IEnumerable<LabResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        var rows = results.Select(static r => LabResultRow.FromModel(r)).ToArray();
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            foreach (var row in rows)
            {
                conn.InsertOrReplace(row);
            }
        });
    }

    public async Task DeleteAsync(Guid id)
    {
        await _db.Connection.DeleteAsync<LabResultRow>(id.ToString("D"));
    }
}
