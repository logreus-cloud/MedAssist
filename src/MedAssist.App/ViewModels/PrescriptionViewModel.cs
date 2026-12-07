using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.Core;
using MedAssist.Core.Models;
using MedAssist.Core.Parsing;
using MedAssist.Core.Scheduling;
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
    private IReadOnlyList<DoseIntake> _scheduledIntakes = [];

    public PrescriptionViewModel(PrescriptionLineParser parser, ScheduleGenerator scheduleGenerator)
    {
        ArgumentNullException.ThrowIfNull(parser);
        ArgumentNullException.ThrowIfNull(scheduleGenerator);
        _parser = parser;
        _scheduleGenerator = scheduleGenerator;
        Lines.CollectionChanged += OnLinesCollectionChanged;
    }

    public ObservableCollection<PrescriptionLineItem> Lines { get; } = [];

    public ObservableCollection<IntakeDayGroup> ScheduleGroups { get; } = [];

    public string DisclaimerText => Disclaimer.Text;

    public bool HasLines => Lines.Count > 0;

    public bool HasNoLines => Lines.Count == 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportIcsCommand))]
    [NotifyPropertyChangedFor(nameof(HasNoSchedule))]
    public partial bool HasSchedule { get; set; }

    public bool HasNoSchedule => !HasSchedule;

    [RelayCommand]
    private void LoadDemo()
    {
        ClearLines();
        ClearSchedule();
        foreach (string line in DemoLines)
            Lines.Add(CreateLineItem(line));
    }

    [RelayCommand]
    private Task CapturePhotoAsync() =>
        ShowAlertAsync(
            "Сфотографировать рецепт",
            "Распознавание фото появится в следующей версии. Используйте Demo mode.");

    [RelayCommand]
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

    private bool CanBuildSchedule() => Lines.Count > 0 && Lines.All(static item => item.IsComplete);

    private bool CanExportIcs() => HasSchedule && _scheduledIntakes.Count > 0;

    private PrescriptionLineItem CreateLineItem(string text) => new(_parser, text, RemoveLine);

    private void RemoveLine(PrescriptionLineItem item) => Lines.Remove(item);

    private void ClearLines()
    {
        foreach (PrescriptionLineItem item in Lines)
            item.PropertyChanged -= OnLineItemPropertyChanged;

        Lines.Clear();
    }

    private void ClearSchedule()
    {
        if (_scheduledIntakes.Count == 0 && ScheduleGroups.Count == 0 && !HasSchedule)
            return;

        _scheduledIntakes = [];
        ScheduleGroups.Clear();
        HasSchedule = false;
        ExportIcsCommand.NotifyCanExecuteChanged();
    }

    private void ApplySchedule(List<DoseIntake> intakes)
    {
        _scheduledIntakes = intakes;
        ScheduleGroups.Clear();

        foreach (IGrouping<DateOnly, DoseIntake> day in intakes.GroupBy(static i => DateOnly.FromDateTime(i.At)))
        {
            IEnumerable<IntakeRow> rows = day.Select(static intake => new IntakeRow(intake));
            ScheduleGroups.Add(new IntakeDayGroup(day.Key, rows));
        }

        HasSchedule = intakes.Count > 0;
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
