using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;
using MedAssist.Vision.Recognition;

namespace MedAssist.App.ViewModels;

/// <summary>Список анализов текущего члена семьи и запуск распознавания бланка.</summary>
public sealed partial class LabsViewModel : ObservableObject
{
    private const string CaptureOption = "Сфотографировать";
    private const string PickOption = "Выбрать фото";

    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _members;
    private readonly IPhotoPicker _photoPicker;
    private readonly IRecognitionSettingsStore _settingsStore;
    private readonly HttpClient _httpClient;
    private readonly ILabReviewSession _reviewSession;
    private CancellationTokenSource? _recognitionCts;

    public LabsViewModel(
        IAppDatabase database,
        ICurrentMemberService members,
        IPhotoPicker photoPicker,
        IRecognitionSettingsStore settingsStore,
        HttpClient httpClient,
        ILabReviewSession reviewSession)
    {
        _database = database;
        _members = members;
        _photoPicker = photoPicker;
        _settingsStore = settingsStore;
        _httpClient = httpClient;
        _reviewSession = reviewSession;
    }

    public ObservableCollection<LabDateGroup> Groups { get; } = [];

    public string Disclaimer => LabDisclaimer.Text;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddManualCommand), nameof(RecognizeCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isRecognizing;

    [ObservableProperty]
    private bool _isEmpty = true;

    [ObservableProperty]
    private bool _showBirthDateBanner;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            MemberProfile member = await _members.GetCurrentAsync();
            var results = await (await _database.LabResultsAsync()).GetForMemberAsync(member.Id);
            ShowBirthDateBanner = member.BirthDate is null;
            ApplyGroups(results, member);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось загрузить анализы: {ex}");
            await Dialogs.AlertAsync("Анализы", "Не удалось загрузить анализы");
        }
    }

    private void ApplyGroups(IReadOnlyList<LabResult> results, MemberProfile member)
    {
        Groups.Clear();
        foreach (var day in results.GroupBy(static r => r.Date).OrderByDescending(static g => g.Key))
        {
            var rows = day.Select(r => ToRow(r, member)).OrderBy(static r => r.Name, StringComparer.CurrentCulture);
            Groups.Add(new LabDateGroup(day.Key.ToString("d MMMM yyyy", LabFormatting.Ru), rows));
        }

        IsEmpty = Groups.Count == 0;
    }

    private static LabRow ToRow(LabResult result, MemberProfile member)
    {
        LabInterpretation? interpretation = LabFormatting.Interpret(result, member);
        string name = interpretation?.Indicator.Name ?? result.IndicatorCode;
        LabStatus status = interpretation?.Status ?? LabStatus.Unknown;
        string statusText = interpretation?.StatusText ?? "нет в справочнике";
        return new LabRow(
            result.Id,
            result.IndicatorCode,
            name,
            LabFormatting.ValueWithUnit(result.Value, result.Unit),
            statusText,
            LabFormatting.StatusColor(status),
            LabFormatting.Range(interpretation?.Range, result.Unit));
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task AddManualAsync() => Dialogs.GoToAsync("labentry");

    [RelayCommand]
    private Task OpenIndicatorAsync(LabRow? row) =>
        row is null ? Task.CompletedTask : Dialogs.GoToAsync($"labindicator?code={Uri.EscapeDataString(row.Code)}");

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RecognizeAsync()
    {
        IsBusy = true;
        try
        {
            PrescriptionImage? image = await PickImageAsync();
            if (image is not null)
                await RecognizeImageAsync(image);
        }
        catch (RecognitionException ex)
        {
            await Dialogs.AlertAsync("Распознавание бланка", ex.Message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка распознавания бланка: {ex}");
            await Dialogs.AlertAsync("Распознавание бланка", "Не удалось распознать фото");
        }
        finally
        {
            IsRecognizing = false;
            IsBusy = false;
        }
    }

    private async Task<PrescriptionImage?> PickImageAsync()
    {
        string[] options = _photoPicker.CanCapture ? [CaptureOption, PickOption] : [PickOption];
        string? choice = await Dialogs.ChooseAsync("Фото бланка анализов", options);
        return choice switch
        {
            CaptureOption => await _photoPicker.CaptureAsync(),
            PickOption => await _photoPicker.PickAsync(),
            _ => null,
        };
    }

    private async Task RecognizeImageAsync(PrescriptionImage image)
    {
        var config = await RecognitionConfig.LoadValidatedAsync(_settingsStore);
        if (config is not { } cfg)
            return;

        var member = await _members.GetCurrentAsync();

        _recognitionCts?.Dispose();
        _recognitionCts = new CancellationTokenSource();
        IsRecognizing = true;
        try
        {
            ILabRecognizer recognizer = RecognizerFactory.CreateLabRecognizer(cfg.Settings, cfg.ApiKey, _httpClient);
            LabRecognitionResult result = await recognizer.RecognizeAsync(image, _recognitionCts.Token);
            if (result.Items.Count == 0)
            {
                await Dialogs.AlertAsync("Распознавание бланка", "На фото не найдено показателей. Попробуйте другое фото или добавьте вручную.");
                return;
            }

            _reviewSession.Put(new LabReviewData(image, result, cfg.Settings.Model, member.Id, member.Name));
            // Абсолютный маршрут: за время распознавания пользователь мог уйти на другую вкладку.
            await Dialogs.GoToAsync("//labs/labreview");
        }
        catch (OperationCanceledException) when (_recognitionCts.IsCancellationRequested)
        {
            // Пользователь отменил распознавание.
        }
    }

    [RelayCommand]
    private void CancelRecognition() => _recognitionCts?.Cancel();

    private bool CanRun() => !IsBusy;
}
