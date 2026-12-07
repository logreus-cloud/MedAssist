using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;

namespace MedAssist.App.ViewModels;

/// <summary>Вариант группы крови в списке.</summary>
public sealed record BloodGroupOption(BloodGroup Value, string Title)
{
    public override string ToString() => Title;
}

/// <summary>Создание и редактирование профиля члена семьи.</summary>
public sealed partial class ProfileEditViewModel : ObservableObject, IQueryAttributable
{
    private const int MaxNameLength = 60;
    private const int MaxTextLength = 2000;

    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _members;
    private readonly IReminderService _reminders;
    private MemberProfile? _existing;

    public ProfileEditViewModel(IAppDatabase database, ICurrentMemberService members, IReminderService reminders)
    {
        _database = database;
        _members = members;
        _reminders = reminders;
        BloodGroups = Enum.GetValues<BloodGroup>()
            .Select(static g => new BloodGroupOption(g, g == BloodGroup.Unknown ? "не указана" : BloodGroupText.ToDisplay(g)))
            .ToArray();
        _selectedBloodGroup = BloodGroups[0];
    }

    public IReadOnlyList<BloodGroupOption> BloodGroups { get; }

    public IReadOnlyList<string> Sexes { get; } = ["Мужской", "Женский"];

    public DateTime MaxDate => DateTime.Today;

    [ObservableProperty] private string _pageTitle = "Новый профиль";
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private bool _hasBirthDate;
    [ObservableProperty] private DateTime _birthDate = DateTime.Today.AddYears(-30);
    [ObservableProperty] private string _selectedSex = "Мужской";
    [ObservableProperty] private BloodGroupOption _selectedBloodGroup;
    [ObservableProperty] private string _allergies = string.Empty;
    [ObservableProperty] private string _chronicConditions = string.Empty;
    [ObservableProperty] private string _vaccinations = string.Empty;
    [ObservableProperty] private string _error = string.Empty;
    [ObservableProperty] private bool _canDelete;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(DeleteCommand))]
    private bool _isBusy;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var raw) && Guid.TryParse(raw?.ToString(), out Guid id))
            LoadCommand.Execute(id);
    }

    [RelayCommand]
    private async Task LoadAsync(Guid id)
    {
        try
        {
            _existing = await (await _database.MembersAsync()).GetAsync(id);
            if (_existing is not null)
                Fill(_existing);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось загрузить профиль: {ex}");
            await Dialogs.AlertAsync("Профиль", "Не удалось загрузить профиль");
        }
    }

    private void Fill(MemberProfile member)
    {
        PageTitle = "Профиль";
        Name = member.Name;
        HasBirthDate = member.BirthDate is not null;
        if (member.BirthDate is { } birth)
            BirthDate = birth.ToDateTime(TimeOnly.MinValue);
        SelectedSex = member.Sex == Sex.Female ? "Женский" : "Мужской";
        SelectedBloodGroup = BloodGroups.First(o => o.Value == member.BloodGroup);
        Allergies = member.Allergies;
        ChronicConditions = member.ChronicConditions;
        Vaccinations = member.Vaccinations;
        CanDelete = !member.IsPrimary;
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task SaveAsync()
    {
        string? problem = Validate();
        if (problem is not null)
        {
            Error = problem;
            return;
        }

        await RunAsync("Не удалось сохранить профиль", async () =>
        {
            MemberProfile member = BuildProfile();
            await (await _database.MembersAsync()).UpsertAsync(member);
            if (_existing is null)
                await _members.SetCurrentAsync(member.Id);
            _members.NotifyMembersChanged();
            await Dialogs.GoToAsync("..");
        });
    }

    private string? Validate()
    {
        string name = Name.Trim();
        if (name.Length == 0)
            return "Укажите имя";
        if (name.Length > MaxNameLength)
            return $"Имя не длиннее {MaxNameLength} символов";
        if (HasBirthDate && BirthDate.Date > DateTime.Today)
            return "Дата рождения не может быть в будущем";
        if (Allergies.Length > MaxTextLength || ChronicConditions.Length > MaxTextLength || Vaccinations.Length > MaxTextLength)
            return $"Текстовые поля не длиннее {MaxTextLength} символов";
        return null;
    }

    private MemberProfile BuildProfile()
    {
        Sex sex = SelectedSex == "Женский" ? Sex.Female : Sex.Male;
        MemberProfile baseProfile = _existing ?? MemberProfile.CreateNew(Name.Trim(), sex);
        return baseProfile with
        {
            Name = Name.Trim(),
            BirthDate = HasBirthDate ? DateOnly.FromDateTime(BirthDate) : null,
            Sex = sex,
            BloodGroup = SelectedBloodGroup.Value,
            Allergies = Allergies.Trim(),
            ChronicConditions = ChronicConditions.Trim(),
            Vaccinations = Vaccinations.Trim(),
        };
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task DeleteAsync()
    {
        if (_existing is not { IsPrimary: false } member
            || !await Dialogs.ConfirmAsync("Удалить профиль?", "Удалить профиль и все его записи, анализы и рецепты?", "Удалить"))
            return;

        await RunAsync("Не удалось удалить профиль", async () =>
        {
            foreach (var prescription in await (await _database.PrescriptionsAsync()).GetForMemberAsync(member.Id))
                await _reminders.CancelAsync(prescription.Id);

            var events = await (await _database.EventsAsync()).GetTimelineAsync(member.Id);
            var paths = await AttachmentFiles.CollectPathsAsync(_database, events.Select(static e => e.Id));
            await (await _database.MembersAsync()).DeleteAsync(member.Id);
            AttachmentFiles.TryDeleteAll(paths);
            _members.NotifyMembersChanged();
            await Dialogs.GoToAsync("..");
        });
    }

    private async Task RunAsync(string failureMessage, Func<Task> action)
    {
        IsBusy = true;
        Error = string.Empty;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"{failureMessage}: {ex}");
            Error = failureMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanRun() => !IsBusy;
}
