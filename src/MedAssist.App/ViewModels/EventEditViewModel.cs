using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.MedBook;

namespace MedAssist.App.ViewModels;

/// <summary>Вид записи в списке.</summary>
public sealed record EventKindOption(MedEventKind Value, string Title)
{
    public override string ToString() => Title;
}

/// <summary>Вложение на экране записи; IsPending — ещё не сохранено в базе.</summary>
public sealed record AttachmentItem(Attachment Attachment, bool IsPending)
{
    public string FileName => Attachment.FileName;

    public string SizeText => AttachmentFiles.SizeText(Attachment.SizeBytes);
}

/// <summary>Создание и редактирование записи медкнижки с вложениями.</summary>
public sealed partial class EventEditViewModel : ObservableObject, IQueryAttributable
{
    private const int MaxTitleLength = 120;
    private const int MaxDetailsLength = 4000;

    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _members;
    private readonly IReminderService _reminders;
    private readonly Guid _newId = Guid.NewGuid();
    private MedEvent? _existing;
    private bool _saved;

    public EventEditViewModel(IAppDatabase database, ICurrentMemberService members, IReminderService reminders)
    {
        _database = database;
        _members = members;
        _reminders = reminders;
        Kinds = Enum.GetValues<MedEventKind>().Select(static k => new EventKindOption(k, MedEventKindText.ToDisplay(k))).ToArray();
        _selectedKind = Kinds.First(static k => k.Value == MedEventKind.Visit);
    }

    public IReadOnlyList<EventKindOption> Kinds { get; }

    public ObservableCollection<AttachmentItem> Attachments { get; } = [];

    private Guid EventId => _existing?.Id ?? _newId;

    [ObservableProperty] private string _pageTitle = "Новая запись";
    [ObservableProperty] private EventKindOption _selectedKind;
    [ObservableProperty] private DateTime _date = DateTime.Today;
    [ObservableProperty] private TimeSpan _time = DateTime.Now.TimeOfDay;
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _details = string.Empty;
    [ObservableProperty] private string _error = string.Empty;
    [ObservableProperty] private bool _canDelete;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(DeleteCommand), nameof(AddFileCommand))]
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
            MemberProfile member = await _members.GetCurrentAsync();
            var events = await (await _database.EventsAsync()).GetTimelineAsync(member.Id);
            _existing = events.FirstOrDefault(e => e.Id == id);
            if (_existing is null)
                return;

            Fill(_existing);
            foreach (var attachment in await (await _database.AttachmentsAsync()).GetForEventAsync(id))
                Attachments.Add(new AttachmentItem(attachment, IsPending: false));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось загрузить запись: {ex}");
            await Dialogs.AlertAsync("Медкнижка", "Не удалось загрузить запись");
        }
    }

    private void Fill(MedEvent medEvent)
    {
        PageTitle = "Запись";
        SelectedKind = Kinds.First(k => k.Value == medEvent.Kind);
        Date = medEvent.At.Date;
        Time = medEvent.At.TimeOfDay;
        Title = medEvent.Title;
        Details = medEvent.Details;
        CanDelete = true;
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task AddFileAsync()
    {
        try
        {
            FileResult? file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Выберите фото или PDF",
                FileTypes = AttachmentFiles.PickerTypes,
            });
            if (file is null)
                return;

            Attachment attachment = await AttachmentFiles.CopyAsync(file, EventId);
            Attachments.Add(new AttachmentItem(attachment, IsPending: true));
        }
        catch (InvalidOperationException ex)
        {
            await Dialogs.AlertAsync("Вложение", ex.Message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось добавить файл: {ex}");
            await Dialogs.AlertAsync("Вложение", "Не удалось добавить файл");
        }
    }

    [RelayCommand]
    private async Task OpenFileAsync(AttachmentItem? item)
    {
        if (item is null)
            return;

        try
        {
            await Launcher.Default.OpenAsync(new OpenFileRequest(item.FileName, new ReadOnlyFile(item.Attachment.StoredPath)));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось открыть файл: {ex}");
            await Dialogs.AlertAsync("Вложение", "Не удалось открыть файл");
        }
    }

    [RelayCommand]
    private async Task RemoveFileAsync(AttachmentItem? item)
    {
        if (item is null || !await Dialogs.ConfirmAsync("Удалить вложение?", item.FileName, "Удалить"))
            return;

        try
        {
            if (!item.IsPending)
                await (await _database.AttachmentsAsync()).DeleteAsync(item.Attachment.Id);
            AttachmentFiles.TryDelete(item.Attachment.StoredPath);
            Attachments.Remove(item);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось удалить вложение: {ex}");
            await Dialogs.AlertAsync("Вложение", "Не удалось удалить вложение");
        }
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

        await RunAsync("Не удалось сохранить запись", async () =>
        {
            Guid memberId = _existing?.MemberId ?? (await _members.GetCurrentAsync()).Id;
            var medEvent = new MedEvent(EventId, memberId, Date.Date + Time, SelectedKind.Value, Title.Trim(), Details.Trim());
            var pending = Attachments.Where(static a => a.IsPending).Select(static a => a.Attachment).ToArray();
            await (await _database.EventsAsync()).UpsertWithAttachmentsAsync(medEvent, pending);
            _saved = true;
            await Dialogs.GoToAsync("..");
        });
    }

    private string? Validate()
    {
        string title = Title.Trim();
        if (title.Length == 0)
            return "Укажите заголовок";
        if (title.Length > MaxTitleLength)
            return $"Заголовок не длиннее {MaxTitleLength} символов";
        if (Details.Length > MaxDetailsLength)
            return $"Детали не длиннее {MaxDetailsLength} символов";
        return null;
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task DeleteAsync()
    {
        if (_existing is null || !await Dialogs.ConfirmAsync("Удалить запись?", _existing.Title, "Удалить"))
            return;

        await RunAsync("Не удалось удалить запись", async () =>
        {
            var paths = Attachments.Select(static a => a.Attachment.StoredPath).ToArray();
            if (_existing.Kind == MedEventKind.Prescription)
                await DeleteLinkedPrescriptionAsync(_existing.Id);
            await (await _database.EventsAsync()).DeleteAsync(_existing.Id);
            AttachmentFiles.TryDeleteAll(paths);
            _saved = true;
            await Dialogs.GoToAsync("..");
        });
    }

    /// <summary>Запись «Рецепт» и сохранённый рецепт имеют общий Id: удаляем рецепт и снимаем его напоминания.</summary>
    private async Task DeleteLinkedPrescriptionAsync(Guid id)
    {
        var prescriptions = await _database.PrescriptionsAsync();
        if (await prescriptions.GetAsync(id) is null)
            return;

        await _reminders.CancelAsync(id);
        await prescriptions.DeleteAsync(id);
    }

    /// <summary>Уход со страницы без сохранения: удалить скопированные, но не сохранённые файлы.</summary>
    public void DiscardPending()
    {
        if (_saved)
            return;

        foreach (var item in Attachments.Where(static a => a.IsPending).ToArray())
        {
            AttachmentFiles.TryDelete(item.Attachment.StoredPath);
            Attachments.Remove(item);
        }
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
