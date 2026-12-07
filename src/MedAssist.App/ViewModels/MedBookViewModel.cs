using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;

namespace MedAssist.App.ViewModels;

/// <summary>Запись хронологии в списке.</summary>
public sealed record TimelineRow(Guid Id, string KindText, string DateText, string Title, string Preview, string AttachmentsText)
{
    public bool HasPreview => Preview.Length > 0;

    public bool HasAttachments => AttachmentsText.Length > 0;
}

/// <summary>Профиль текущего члена семьи и хронология его записей.</summary>
public sealed partial class MedBookViewModel : ObservableObject
{
    private const string NotSpecified = "не указано";

    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _members;
    private Guid _memberId;

    public MedBookViewModel(IAppDatabase database, ICurrentMemberService members)
    {
        _database = database;
        _members = members;
    }

    public ObservableCollection<TimelineRow> Timeline { get; } = [];

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _ageText = string.Empty;
    [ObservableProperty] private string _sexText = string.Empty;
    [ObservableProperty] private string _bloodGroupText = string.Empty;
    [ObservableProperty] private string _allergies = string.Empty;
    [ObservableProperty] private string _chronicConditions = string.Empty;
    [ObservableProperty] private string _vaccinations = string.Empty;
    [ObservableProperty] private bool _isTimelineEmpty = true;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            MemberProfile member = await _members.GetCurrentAsync();
            ApplyProfile(member);
            var events = await (await _database.EventsAsync()).GetTimelineAsync(member.Id);
            await ApplyTimelineAsync(events);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось загрузить медкнижку: {ex}");
            await Dialogs.AlertAsync("Медкнижка", "Не удалось загрузить медкнижку");
        }
    }

    private void ApplyProfile(MemberProfile member)
    {
        _memberId = member.Id;
        Name = member.Name;
        AgeText = member.BirthDate is { } birth
            ? AgePhrase(LabInterpreter.AgeYears(birth, DateOnly.FromDateTime(DateTime.Today)))
            : "дата рождения не указана";
        SexText = member.Sex == Sex.Female ? "Женский" : "Мужской";
        BloodGroupText = member.BloodGroup == BloodGroup.Unknown ? NotSpecified : Core.MedBook.BloodGroupText.ToDisplay(member.BloodGroup);
        Allergies = OrNotSpecified(member.Allergies);
        ChronicConditions = OrNotSpecified(member.ChronicConditions);
        Vaccinations = OrNotSpecified(member.Vaccinations);
    }

    private async Task ApplyTimelineAsync(IReadOnlyList<MedEvent> events)
    {
        var attachments = await _database.AttachmentsAsync();
        var rows = new List<TimelineRow>(events.Count);
        foreach (var medEvent in events.OrderByDescending(static e => e.At))
        {
            int count = (await attachments.GetForEventAsync(medEvent.Id)).Count;
            rows.Add(new TimelineRow(
                medEvent.Id,
                MedEventKindText.ToDisplay(medEvent.Kind),
                medEvent.At.ToString("dd.MM.yyyy HH:mm", LabFormatting.Ru),
                medEvent.Title,
                FirstLines(medEvent.Details, 2),
                count > 0 ? $"Вложений: {count}" : string.Empty));
        }

        Timeline.Clear();
        foreach (var row in rows)
            Timeline.Add(row);
        IsTimelineEmpty = Timeline.Count == 0;
    }

    [RelayCommand]
    private Task AddMemberAsync() => Dialogs.GoToAsync("profileedit");

    [RelayCommand]
    private Task EditProfileAsync() =>
        _memberId == Guid.Empty ? Task.CompletedTask : Dialogs.GoToAsync($"profileedit?id={_memberId:D}");

    [RelayCommand]
    private Task AddEventAsync() => Dialogs.GoToAsync("eventedit");

    [RelayCommand]
    private Task OpenEventAsync(TimelineRow? row) =>
        row is null ? Task.CompletedTask : Dialogs.GoToAsync($"eventedit?id={row.Id:D}");

    public static string AgePhrase(int years)
    {
        int lastTwo = years % 100, last = years % 10;
        string word = lastTwo is >= 11 and <= 14 ? "лет" : last switch
        {
            1 => "год",
            2 or 3 or 4 => "года",
            _ => "лет",
        };
        return $"{years} {word}";
    }

    private static string OrNotSpecified(string value) => string.IsNullOrWhiteSpace(value) ? NotSpecified : value.Trim();

    private static string FirstLines(string text, int count)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string preview = string.Join(Environment.NewLine, lines.Take(count));
        return lines.Length > count ? preview + " …" : preview;
    }
}
