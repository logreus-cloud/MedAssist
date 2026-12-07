using MedAssist.Core.MedBook;

namespace MedAssist.App.Services;

/// <summary>Управляет списком членов семьи и текущим выбранным профилем.</summary>
public interface ICurrentMemberService
{
    event EventHandler? CurrentChanged;

    Task<IReadOnlyList<MemberProfile>> GetMembersAsync();

    Task<MemberProfile> GetCurrentAsync();

    Task SetCurrentAsync(Guid id);

    void NotifyMembersChanged();
}
