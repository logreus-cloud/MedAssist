using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core;
using MedAssist.Core.MedBook;
using MedAssist.Core.Models;
using MedAssist.Core.Parsing;
using MedAssist.Core.Scheduling;
using MedAssist.Data;
using MedAssist.Vision.Recognition;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Storage;

namespace MedAssist.App.ViewModels;

/// <summary>Модель представления экрана проверки рецепта и построения расписания.</summary>
public sealed partial class PrescriptionViewModel : ObservableObject
{
    private static readonly string[] DemoLines =
    [
        "Амоксицилин 1 таб. 3 р/д после еды 7 дней",
        "Омепразол 1 капс. 1 р/д до еды 14 дней",
        "Ибупрофен 1 таб. после еды"
    ];

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly PrescriptionLineParser _parser;
    private readonly ScheduleGenerator _scheduleGenerator;
    private readonly IPhotoPicker _photoPicker;
    private readonly IRecognitionSettingsStore _settingsStore;
    private readonly HttpClient _httpClient;
    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _currentMemberService;
    private readonly IReminderService _reminderService;
    private IReadOnlyList<DoseIntake> _scheduledIntakes = [];
    private CancellationTokenSource? _recognitionCts;
    private Guid? _savedPrescriptionId;
    private Guid? _savedForMemberId;

    public PrescriptionViewModel(
        PrescriptionLineParser parser,
        ScheduleGenerator scheduleGenerator,
        IPhotoPicker photoPicker,
        IRecognitionSettingsStore settingsStore,
        HttpClient httpClient,
        IAppDatabase database,
        ICurrentMemberService currentMemberService,
        IReminderService reminderService)
    {
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(scheduleGenerator);
        ArgumentNullException.ThrowIfNull(photoPicker);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(currentMemberService);
        ArgumentNullException.ThrowIfNull(reminderService);
        _parser = parser;
        _scheduleGenerator = scheduleGenerator;
        _photoPicker = photoPicker;
        _settingsStore = settingsStore;
        _httpClient = httpClient;
        _database = database;
        _currentMemberService = currentMemberService;
        _reminderService = reminderService;
        RecognizedModelLabel = string.Empty;
        SaveStatus = string.Empty;
        RemindersStatus = string.Empty;
        Lines.CollectionChanged += OnLinesCollectionChanged;
    }

    public ObservableCollection<PrescriptionLineItem> Lines { get; } = [];

    public ObservableCollection<IntakeDayGroup> ScheduleGroups { get; } = [];

    public string DisclaimerText => Disclaimer.Text;

    public bool CanCapture => _photoPicker.CanCapture;

    public bool HasLines => Lines.Count > 0;

    public bool HasNoLines => Lines.Count == 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveToMedBookCommand))]
    [NotifyCanExecuteChangedFor(nameof(EnableRemindersCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportIcsCommand))]
    [NotifyPropertyChangedFor(nameof(HasNoSchedule))]
    public partial bool HasSchedule { get; set; }

    public bool HasNoSchedule => !HasSchedule;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview))]
    public partial ImageSource? PreviewImage { get; set; }

    public bool HasPreview => PreviewImage is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecognizedModel))]
    public partial string RecognizedModelLabel { get; set; }

    public bool HasRecognizedModel => !string.IsNullOrEmpty(RecognizedModelLabel);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaveStatus))]
    public partial string SaveStatus { get; set; }

    public bool HasSaveStatus => !string.IsNullOrEmpty(SaveStatus);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRemindersStatus))]
    public partial string RemindersStatus { get; set; }

    public bool HasRemindersStatus => !string.IsNullOrEmpty(RemindersStatus);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CapturePhotoCommand))]
    [NotifyCanExecuteChangedFor(nameof(PickPhotoCommand))]
    [NotifyCanExecuteChangedFor(nameof(LoadDemoCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddLineCommand))]
    [NotifyCanExecuteChangedFor(nameof(BuildScheduleCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveToMedBookCommand))]
    [NotifyCanExecuteChangedFor(nameof(EnableRemindersCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportIcsCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelRecognitionCommand))]
    public partial bool IsRecognizing { get; set; }

    [RelayCommand(CanExecute = nameof(CanStartAction))]
    private void LoadDemo()
    {
        ClearPreview();
        ClearLines();
        ClearSchedule();
        foreach (string line in DemoLines)
            Lines.Add(CreateLineItem(line));
    }

    [RelayCommand(CanExecute = nameof(CanCapturePhoto))]
    private Task CapturePhotoAsync() =>
        AcquireAndRecognizeAsync(_photoPicker.CaptureAsync);

    [RelayCommand(CanExecute = nameof(CanStartAction))]
    private Task PickPhotoAsync() =>
        AcquireAndRecognizeAsync(_photoPicker.PickAsync);

    [RelayCommand(CanExecute = nameof(CanCancelRecognition))]
    private void CancelRecognition()
    {
        try
        {
            _recognitionCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    [RelayCommand(CanExecute = nameof(CanStartAction))]
    private void AddLine() => Lines.Add(CreateLineItem(string.Empty));

    [RelayCommand(CanExecute = nameof(CanBuildSchedule))]
    private async Task BuildScheduleAsync()
    {
        try
        {
            DateOnly startDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
            var allIntakes = new List<DoseIntake>();

            foreach (PrescriptionLineItem item in Lines)
            {
                if (item.Dose is null)
                    continue;

                allIntakes.AddRange(_scheduleGenerator.Build(item.Dose, startDate, SleepSchedule.Default));
            }

            allIntakes.Sort(CompareIntakes);
            ApplySchedule(allIntakes);
        }
        catch (ArgumentException ex)
        {
            await ShowAlertAsync("Не удалось построить расписание", ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveOrRemind))]
    private async Task SaveToMedBookAsync()
    {
        if (IsBusy || _scheduledIntakes.Count == 0)
            return;

        IsBusy = true;
        try
        {
            await SavePrescriptionCoreAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveOrRemind))]
    private async Task EnableRemindersAsync()
    {
        if (IsBusy || _scheduledIntakes.Count == 0)
            return;

        IsBusy = true;
        try
        {
            Guid? prescriptionId = await SavePrescriptionCoreAsync();
            if (prescriptionId is null)
                return;

            ReminderResult result = await _reminderService.ScheduleAsync(prescriptionId.Value, _scheduledIntakes);
            if (!result.Success)
            {
                await ShowAlertAsync("Напоминания", result.Message);
                return;
            }

            PrescriptionRepository prescriptions = await _database.PrescriptionsAsync();
            await prescriptions.UpdateRemindersAsync(prescriptionId.Value, true);
            RemindersStatus = $"Напоминания: {result.Count}";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка включения напоминаний: {ex}");
            await ShowAlertAsync("Напоминания", "Не удалось включить напоминания");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportIcs))]
    private async Task ExportIcsAsync()
    {
        if (_scheduledIntakes.Count == 0)
            return;

        try
        {
            string ics = IcsExporter.Export(_scheduledIntakes);
            string filePath = Path.Combine(FileSystem.CacheDirectory, "medassist-schedule.ics");
            await File.WriteAllTextAsync(filePath, ics, Utf8NoBom);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Экспорт расписания приёма",
                File = new ShareFile(filePath, "text/calendar")
            });
        }
        catch (Exception ex)
        {
            await ShowAlertAsync("Ошибка экспорта", $"Не удалось экспортировать календарь: {ex.Message}");
        }
    }

    partial void OnIsBusyChanged(bool value)
    {
        bool isEditable = !value;
        foreach (PrescriptionLineItem item in Lines)
            item.IsEditable = isEditable;
    }

    private bool CanStartAction() => !IsBusy;

    private bool CanCapturePhoto() => CanCapture && !IsBusy;

    private bool CanCancelRecognition() => IsRecognizing;

    private bool CanBuildSchedule() => !IsBusy && Lines.Count > 0 && Lines.All(static item => item.IsComplete);

    private bool CanSaveOrRemind() => !IsBusy && HasSchedule && _scheduledIntakes.Count > 0;

    private bool CanExportIcs() => !IsBusy && HasSchedule && _scheduledIntakes.Count > 0;

    private PrescriptionLineItem CreateLineItem(string text, double? confidence = null) =>
        new(_parser, text, RemoveLine, confidence, !IsBusy);

    private async Task AcquireAndRecognizeAsync(Func<Task<PrescriptionImage?>> pickImageAsync)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            PrescriptionImage? image;
            try
            {
                image = await pickImageAsync();
            }
            catch (RecognitionException ex)
            {
                await ShowAlertAsync("Распознавание рецепта", ex.Message);
                return;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ошибка выбора фото рецепта: {ex}");
                await ShowAlertAsync("Распознавание рецепта", "Не удалось распознать фото");
                return;
            }

            if (image is null)
                return;

            byte[] previewBytes = image.Bytes;
            PreviewImage = ImageSource.FromStream(() => new MemoryStream(previewBytes));
            RecognizedModelLabel = string.Empty;

            await RecognizeImageAsync(image);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<(RecognitionSettings Settings, string? ApiKey)?> LoadValidatedSettingsAsync()
    {
        RecognitionSettings settings = _settingsStore.Load();
        string? apiKey = await _settingsStore.GetApiKeyAsync(settings.Provider);
        IReadOnlyList<string> problems = settings.Validate(apiKey);
        if (problems.Count == 0)
            return (settings, apiKey);

        await ShowAlertAsync(
            "Настройки распознавания",
            $"Настройте распознавание: {string.Join("; ", problems)}");
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync("//settings");
        return null;
    }

    private async Task RecognizeImageAsync(PrescriptionImage image)
    {
        var config = await LoadValidatedSettingsAsync();
        if (config is null)
            return;

        (RecognitionSettings settings, string? apiKey) = config.Value;
        RecognizedModelLabel = $"Модель: {settings.Model}";
        CancellationTokenSource cts = ReplaceRecognitionCts();
        IsRecognizing = true;
        try
        {
            IPrescriptionRecognizer recognizer = RecognizerFactory.Create(settings, apiKey, _httpClient);
            RecognitionResult result = await recognizer.RecognizeAsync(image, cts.Token);
            if (result.Lines.Count == 0)
            {
                await ShowAlertAsync(
                    "Распознавание рецепта",
                    "На фото не найдено назначений. Попробуйте другое фото или введите строки вручную.");
                return;
            }

            ApplyRecognizedLines(result.Lines);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (RecognitionException ex)
        {
            await ShowAlertAsync("Распознавание рецепта", ex.Message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка распознавания рецепта: {ex}");
            await ShowAlertAsync("Распознавание рецепта", "Не удалось распознать фото");
        }
        finally
        {
            if (Interlocked.CompareExchange(ref _recognitionCts, null, cts) == cts)
                cts.Dispose();

            IsRecognizing = false;
        }
    }

    private CancellationTokenSource ReplaceRecognitionCts()
    {
        var next = new CancellationTokenSource();
        CancellationTokenSource? previous = Interlocked.Exchange(ref _recognitionCts, next);
        if (previous is not null)
        {
            try
            {
                previous.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            previous.Dispose();
        }

        return next;
    }

    private async Task<Guid?> SavePrescriptionCoreAsync()
    {
        try
        {
            MemberProfile member = await _currentMemberService.GetCurrentAsync();
            if (_savedPrescriptionId is Guid existingId && _savedForMemberId == member.Id)
            {
                SaveStatus = "Сохранено в медкнижку";
                return existingId;
            }

            List<string> lines = Lines
                .Select(static item => (item.Text ?? string.Empty).Trim())
                .Where(static text => !string.IsNullOrEmpty(text))
                .ToList();

            DateTime now = DateTime.Now;
            DateOnly startDate = DateOnly.FromDateTime(_scheduledIntakes[0].At);
            Guid prescriptionId = Guid.NewGuid();
            var prescription = new SavedPrescription(prescriptionId, member.Id, now, lines, startDate, false);
            // Общий Id: удаление записи в медкнижке находит рецепт и отменяет его напоминания.
            var medEvent = new MedEvent(
                prescriptionId,
                member.Id,
                now,
                MedEventKind.Prescription,
                BuildEventTitle(),
                string.Join("\n", lines));

            PrescriptionRepository prescriptions = await _database.PrescriptionsAsync();
            await prescriptions.AddWithEventAsync(prescription, medEvent);

            _savedPrescriptionId = prescriptionId;
            _savedForMemberId = member.Id;
            SaveStatus = "Сохранено в медкнижку";
            return prescriptionId;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка сохранения рецепта в медкнижку: {ex}");
            string message = ex is InvalidOperationException ? ex.Message : "Не удалось сохранить рецепт в медкнижку";
            await ShowAlertAsync("Ошибка сохранения", message);
            return null;
        }
    }

    private string BuildEventTitle()
    {
        var drugs = new List<string>();
        var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (PrescriptionLineItem item in Lines)
        {
            string? drug = item.Dose?.Drug;
            if (!string.IsNullOrWhiteSpace(drug) && seen.Add(drug.Trim()))
                drugs.Add(drug.Trim());
        }

        return drugs.Count > 0 ? $"Рецепт: {string.Join(", ", drugs)}" : "Рецепт";
    }

    private void ApplyRecognizedLines(IReadOnlyList<RecognizedLine> recognizedLines)
    {
        ClearLines();
        ClearSchedule();
        foreach (RecognizedLine line in recognizedLines)
            Lines.Add(CreateLineItem(line.Text, line.Confidence));
    }

    private void ClearPreview()
    {
        PreviewImage = null;
        RecognizedModelLabel = string.Empty;
    }

    private void RemoveLine(PrescriptionLineItem item)
    {
        if (IsBusy)
            return;

        Lines.Remove(item);
    }

    private void ClearLines()
    {
        foreach (PrescriptionLineItem item in Lines)
            item.PropertyChanged -= OnLineItemPropertyChanged;

        Lines.Clear();
    }

    private void ClearSavedState()
    {
        _savedPrescriptionId = null;
        _savedForMemberId = null;
        SaveStatus = string.Empty;
        RemindersStatus = string.Empty;
    }

    private void ClearSchedule()
    {
        ClearSavedState();
        if (_scheduledIntakes.Count == 0 && ScheduleGroups.Count == 0 && !HasSchedule)
            return;

        _scheduledIntakes = [];
        ScheduleGroups.Clear();
        HasSchedule = false;
        SaveToMedBookCommand.NotifyCanExecuteChanged();
        EnableRemindersCommand.NotifyCanExecuteChanged();
        ExportIcsCommand.NotifyCanExecuteChanged();
    }

    private void ApplySchedule(List<DoseIntake> intakes)
    {
        ClearSavedState();
        _scheduledIntakes = intakes;
        ScheduleGroups.Clear();

        foreach (IGrouping<DateOnly, DoseIntake> day in intakes.GroupBy(static i => DateOnly.FromDateTime(i.At)))
        {
            IEnumerable<IntakeRow> rows = day.Select(static intake => new IntakeRow(intake));
            ScheduleGroups.Add(new IntakeDayGroup(day.Key, rows));
        }

        HasSchedule = intakes.Count > 0;
        SaveToMedBookCommand.NotifyCanExecuteChanged();
        EnableRemindersCommand.NotifyCanExecuteChanged();
        ExportIcsCommand.NotifyCanExecuteChanged();
    }

    private void OnLinesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (PrescriptionLineItem item in e.OldItems)
                item.PropertyChanged -= OnLineItemPropertyChanged;
        }

        if (e.NewItems is not null)
        {
            foreach (PrescriptionLineItem item in e.NewItems)
                item.PropertyChanged += OnLineItemPropertyChanged;
        }

        ClearSchedule();
        OnPropertyChanged(nameof(HasLines));
        OnPropertyChanged(nameof(HasNoLines));
        BuildScheduleCommand.NotifyCanExecuteChanged();
    }

    private void OnLineItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PrescriptionLineItem.Text))
            ClearSchedule();

        if (e.PropertyName is nameof(PrescriptionLineItem.IsComplete) or nameof(PrescriptionLineItem.Text))
            BuildScheduleCommand.NotifyCanExecuteChanged();
    }

    private static int CompareIntakes(DoseIntake a, DoseIntake b)
    {
        int byTime = a.At.CompareTo(b.At);
        return byTime != 0 ? byTime : string.Compare(a.Drug, b.Drug, StringComparison.CurrentCultureIgnoreCase);
    }

    private static Task ShowAlertAsync(string title, string message) =>
        Shell.Current is not null
            ? Shell.Current.DisplayAlertAsync(title, message, "ОК")
            : Task.CompletedTask;
}
