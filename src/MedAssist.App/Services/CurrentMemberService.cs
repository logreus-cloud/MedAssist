using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;
using MedAssist.Data;
using Microsoft.Maui.Storage;

namespace MedAssist.App.Services;

/// <summary>Хранит выбор текущего члена семьи в Preferences и уведомляет подписчиков.</summary>
public sealed class CurrentMemberService : ICurrentMemberService
{
    private const string CurrentMemberIdKey = "current_member_id";
    private const string DefaultPrimaryName = "Я";

    private readonly IAppDatabase _database;
    private readonly SemaphoreSlim _ensureLock = new(1, 1);

    public CurrentMemberService(IAppDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public event EventHandler? CurrentChanged;

    public async Task<IReadOnlyList<MemberProfile>> GetMembersAsync()
    {
        MemberRepository repository = await _database.MembersAsync();
        IReadOnlyList<MemberProfile> members = await repository.GetAllAsync();
        if (members.Count > 0)
            return members;

        await _ensureLock.WaitAsync();
        try
        {
            members = await repository.GetAllAsync();
            if (members.Count > 0)
                return members;

            MemberProfile primary = await repository.EnsurePrimaryAsync(DefaultPrimaryName, Sex.Male);
            members = await repository.GetAllAsync();
            return members.Count > 0 ? members : [primary];
        }
        finally
        {
            _ensureLock.Release();
        }
    }

    public async Task<MemberProfile> GetCurrentAsync()
    {
        IReadOnlyList<MemberProfile> members = await GetMembersAsync();
        string rawId = Preferences.Default.Get(CurrentMemberIdKey, string.Empty);
        if (Guid.TryParse(rawId, out Guid savedId))
        {
            MemberProfile? saved = members.FirstOrDefault(member => member.Id == savedId);
            if (saved is not null)
                return saved;
        }

        return members.FirstOrDefault(static member => member.IsPrimary) ?? members[0];
    }

    public async Task SetCurrentAsync(Guid id)
    {
        MemberRepository repository = await _database.MembersAsync();
        MemberProfile? member = await repository.GetAsync(id);
        if (member is null)
            return;

        string rawId = Preferences.Default.Get(CurrentMemberIdKey, string.Empty);
        if (Guid.TryParse(rawId, out Guid currentId) && currentId == id)
            return;

        Preferences.Default.Set(CurrentMemberIdKey, id.ToString("D"));
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NotifyMembersChanged() =>
        CurrentChanged?.Invoke(this, EventArgs.Empty);
}
