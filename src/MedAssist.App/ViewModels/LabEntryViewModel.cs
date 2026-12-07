using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.Labs;

namespace MedAssist.App.ViewModels;

/// <summary>Вариант показателя в выпадающем списке.</summary>
public sealed record IndicatorOption(LabIndicator? Indicator, string Title)
{
    public static readonly IndicatorOption Skip = new(null, "— пропустить —");

    public static IndicatorOption For(LabIndicator indicator) => new(indicator, $"{indicator.Name} ({indicator.Unit})");

    public override string ToString() => Title;
}

/// <summary>Ручное добавление одного результата анализа.</summary>
public sealed partial class LabEntryViewModel : ObservableObject
{
    private readonly IAppDatabase _database;
    private readonly ICurrentMemberService _members;

    public LabEntryViewModel(IAppDatabase database, ICurrentMemberService members)
    {
        _database = database;
        _members = members;
        Options = LabCatalog.All.Select(IndicatorOption.For).ToArray();
        _selectedOption = Options[0];
    }

    public IReadOnlyList<IndicatorOption> Options { get; }

    public DateTime MaxDate => DateTime.Today;

    [ObservableProperty]
    private IndicatorOption _selectedOption;

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private DateTime _date = DateTime.Today;

    [ObservableProperty]
    private string _error = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isBusy;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (SelectedOption.Indicator is not { } indicator)
        {
            Error = "Выберите показатель";
            return;
        }

        if (!LabFormatting.TryParseNonNegative(ValueText, out decimal value))
        {
            Error = "Введите неотрицательное число";
            return;
        }

        if (Date.Date > DateTime.Today)
        {
            Error = "Дата анализа не может быть в будущем";
            return;
        }

        await PersistAsync(indicator, value);
    }

    private async Task PersistAsync(LabIndicator indicator, decimal value)
    {
        IsBusy = true;
        Error = string.Empty;
        try
        {
            var member = await _members.GetCurrentAsync();
            await LabResultSaver.SaveAsync(_database, member, DateOnly.FromDateTime(Date), [(indicator, value)]);
            await Dialogs.GoToAsync("..");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось сохранить анализ: {ex}");
            Error = "Не удалось сохранить анализ";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSave() => !IsBusy;
}
