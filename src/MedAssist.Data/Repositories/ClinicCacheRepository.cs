using MedAssist.Core.Clinics;
using MedAssist.Data.Rows;

namespace MedAssist.Data.Repositories;

public sealed class ClinicCacheRepository
{
    private readonly MedAssistDatabase _db;

    public ClinicCacheRepository(MedAssistDatabase db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    public async Task SaveAsync(IEnumerable<Clinic> clinics, double centerLat, double centerLon)
    {
        ArgumentNullException.ThrowIfNull(clinics);

        var fetchedAtUtc = DateTime.UtcNow;
        var rows = clinics
            .Select(c => ClinicCacheRow.FromModel(c, centerLat, centerLon, fetchedAtUtc))
            .ToArray();

        // Пустой результат не затирает ранее сохранённые данные: они пригодятся без сети.
        if (rows.Length == 0)
        {
            return;
        }

        await _db.Connection.RunInTransactionAsync(conn =>
        {
            conn.Execute("DELETE FROM clinic_cache");
            foreach (var row in rows)
            {
                conn.InsertOrReplace(row);
            }
        });
    }

    public async Task<IReadOnlyList<Clinic>> GetNearAsync(double lat, double lon, double radiusKm)
    {
        var rows = await _db.Connection.Table<ClinicCacheRow>().ToListAsync();
        return rows
            .Select(static r => r.ToModel())
            .Where(c => c.DistanceKmTo(lat, lon) <= radiusKm)
            .OrderBy(c => c.DistanceKmTo(lat, lon))
            .ToArray();
    }

    public async Task<DateTime?> GetLastFetchedAtAsync()
    {
        var row = await _db.Connection.Table<ClinicCacheRow>()
            .OrderByDescending(r => r.FetchedAtUtc)
            .FirstOrDefaultAsync();
        return row is null ? null : DateTime.SpecifyKind(row.FetchedAtUtc, DateTimeKind.Utc);
    }
}
