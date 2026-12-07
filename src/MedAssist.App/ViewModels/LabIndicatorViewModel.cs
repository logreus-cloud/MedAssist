using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Controls;
using MedAssist.App.Services;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;

namespace MedAssist.App.ViewModels;

/// <summary>Строка истории показателя.</summary>
public sealed record LabHistoryRow(Guid Id, string DateText, string ValueText, string StatusText, Color StatusColor);

/// <summary>Показатель: объяснение, норма, график динамики и история.</summary>
public sealed partial class LabIndicatorViewModel : ObservableObject, IQueryAttributable
{
    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _members;
    private string _code = string.Empty;

    public LabIndicatorViewModel(IAppDatabase database, ICurrentMemberService members)
    {
        _database = database;
        _members = members;
    }

    public LabTrendDrawable Trend { get; } = new();

    public ObservableCollection<LabHistoryRow> History { get; } = [];

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _explanation = string.Empty;

    [ObservableProperty]
    private string _normText = string.Empty;

    [ObservableProperty]
    private string _selectedPointText = "Нажмите на график, чтобы увидеть значение.";

    [ObservableProperty]
    private bool _hasTrend;

    /// <summary>Вызывается после обновления данных графика, чтобы страница перерисовала GraphicsView.</summary>
    public event EventHandler? TrendChanged;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("code", out var code) && code is string text)
            _code = Uri.UnescapeDataString(text);
        LoadCommand.Execute(null);
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        LabIndicator? indicator = LabCatalog.Find(_code);
        if (indicator is null)
            return;

        try
        {
            MemberProfile member = await _members.GetCurrentAsync();
            var history = await (await _database.LabResultsAsync()).GetHistoryAsync(member.Id, indicator.Code);
            Apply(indicator, member, history);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось загрузить историю показателя: {ex}");
            await Dialogs.AlertAsync("Анализы", "Не удалось загрузить историю показателя");
        }
    }

    private void Apply(LabIndicator indicator, MemberProfile member, IReadOnlyList<LabResult> history)
    {
        Title = indicator.Name;
        Explanation = indicator.Explanation;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var current = LabInterpreter.Interpret(indicator, 1m, member.Sex, LabFormatting.AgeFor(member, today));
        NormText = LabFormatting.Range(current.Range, indicator.Unit);

        var ordered = history.OrderBy(static r => r.Date).ToList();
        var interpreted = ordered
            .Select(r => (Result: r, Interp: LabInterpreter.Interpret(indicator, r.Value, member.Sex, LabFormatting.AgeFor(member, r.Date))))
            .ToList();

        Trend.Points = interpreted.Select(static x => new TrendPoint(x.Result.Date, x.Result.Value, x.Interp.Status)).ToList();
        Trend.Low = current.Range?.Low;
        Trend.High = current.Range?.High;
        Trend.Unit = indicator.Unit;
        HasTrend = interpreted.Count > 0;

        History.Clear();
        foreach (var (result, interp) in Enumerable.Reverse(interpreted))
        {
            History.Add(new LabHistoryRow(
                result.Id,
                result.Date.ToString("dd.MM.yyyy", LabFormatting.Ru),
                LabFormatting.ValueWithUnit(result.Value, result.Unit),
                interp.StatusText,
                LabFormatting.StatusColor(interp.Status)));
        }

        TrendChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SelectPoint(int index)
    {
        if (index < 0 || index >= Trend.Points.Count)
            return;

        var row = History[History.Count - 1 - index];
        SelectedPointText = $"{row.DateText}: {row.ValueText} — {row.StatusText}";
    }

    [RelayCommand]
    private async Task DeleteAsync(LabHistoryRow? row)
    {
        if (row is null || !await Dialogs.ConfirmAsync("Удалить результат?", $"{row.DateText}: {row.ValueText}", "Удалить"))
            return;

        try
        {
            await (await _database.LabResultsAsync()).DeleteAsync(row.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось удалить результат: {ex}");
            await Dialogs.AlertAsync("Анализы", "Не удалось удалить результат");
        }
    }
}
