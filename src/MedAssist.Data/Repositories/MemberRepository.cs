using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;
using MedAssist.Data.Rows;

namespace MedAssist.Data.Repositories;

public sealed class MemberRepository
{
    private readonly MedAssistDatabase _db;

    public MemberRepository(MedAssistDatabase db)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
    }

    public async Task<IReadOnlyList<MemberProfile>> GetAllAsync()
    {
        var rows = await _db.Connection.Table<MemberRow>().ToListAsync();
        return rows
            .Select(static r => r.ToModel())
            .OrderByDescending(static m => m.IsPrimary)
            .ThenBy(static m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<MemberProfile?> GetAsync(Guid id)
    {
        var row = await _db.Connection.FindAsync<MemberRow>(id.ToString("D"));
        return row?.ToModel();
    }

    public async Task UpsertAsync(MemberProfile member)
    {
        ArgumentNullException.ThrowIfNull(member);
        var row = MemberRow.FromModel(member);
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            // Основной профиль может быть только один.
            if (row.IsPrimary)
            {
                conn.Execute("UPDATE members SET IsPrimary = 0 WHERE Id <> ?", row.Id);
            }

            conn.InsertOrReplace(row);
        });
    }

    public async Task DeleteAsync(Guid id)
    {
        string memberId = id.ToString("D");
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            conn.Execute(
                "DELETE FROM attachments WHERE EventId IN (SELECT Id FROM med_events WHERE MemberId = ?)",
                memberId);
            conn.Execute("DELETE FROM med_events WHERE MemberId = ?", memberId);
            conn.Execute("DELETE FROM lab_results WHERE MemberId = ?", memberId);
            conn.Execute("DELETE FROM prescriptions WHERE MemberId = ?", memberId);
            conn.Execute("DELETE FROM members WHERE Id = ?", memberId);
        });
    }

    public async Task<MemberProfile> EnsurePrimaryAsync(string defaultName, Sex sex)
    {
        string name = string.IsNullOrWhiteSpace(defaultName) ? "Я" : defaultName.Trim();
        MemberRow? result = null;

        // Проверка и вставка в одной транзакции: параллельные вызовы не создадут два профиля «Я».
        await _db.Connection.RunInTransactionAsync(conn =>
        {
            var rows = conn.Table<MemberRow>().ToList();
            result = rows.FirstOrDefault(static r => r.IsPrimary);
            if (result is not null)
            {
                return;
            }

            if (rows.Count > 0)
            {
                // Основной профиль удалён — основным становится первый по имени.
                result = rows.OrderBy(static r => r.Name, StringComparer.OrdinalIgnoreCase).First();
                result.IsPrimary = true;
                conn.Update(result);
                return;
            }

            result = MemberRow.FromModel(MemberProfile.CreateNew(name, sex) with { IsPrimary = true });
            conn.Insert(result);
        });

        return result!.ToModel();
    }
}
