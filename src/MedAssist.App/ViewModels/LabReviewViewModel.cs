using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.Labs;

namespace MedAssist.App.ViewModels;

/// <summary>Обязательный экран подтверждения распознанного бланка анализов.</summary>
public sealed partial class LabReviewViewModel : ObservableObject
{
    private readonly IAppDatabase _database;
    private byte[]? _imageBytes;
    private Guid _memberId;

    public LabReviewViewModel(IAppDatabase database, ILabReviewSession session)
    {
        _database = database;
        IReadOnlyList<IndicatorOption> options =
            [IndicatorOption.Skip, .. LabCatalog.All.Select(IndicatorOption.For)];

        LabReviewData? data = session.Take();
        if (data is null)
            return;

        _imageBytes = data.Image.Bytes;
        _memberId = data.MemberId;
        MemberText = $"Член семьи: {data.MemberName}";
        ModelText = $"Модель: {data.ModelName}";
        _date = data.Result.Date is { } date && date <= DateOnly.FromDateTime(DateTime.Today)
            ? date.ToDateTime(TimeOnly.MinValue)
            : DateTime.Today;
        foreach (var item in data.Result.Items)
        {
            var reviewItem = new LabReviewItem(item, options);
            reviewItem.PropertyChanged += OnItemChanged;
            Items.Add(reviewItem);
        }
    }

    public ObservableCollection<LabReviewItem> Items { get; } = [];

    public ImageSource? Preview =>
        _imageBytes is { } bytes ? ImageSource.FromStream(() => new MemoryStream(bytes)) : null;

    public bool HasData => Items.Count > 0;

    public string ModelText { get; } = string.Empty;

    public string MemberText { get; } = string.Empty;

    public DateTime MaxDate => DateTime.Today;

    public string SaveText => $"Сохранить ({Items.Count(static i => i.IsIncluded)})";

    [ObservableProperty]
    private DateTime _date = DateTime.Today;

    [ObservableProperty]
    private string _error = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isBusy;

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LabReviewItem.IsIncluded))
            OnPropertyChanged(nameof(SaveText));
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var selected = new List<(LabIndicator Indicator, decimal Value)>();
        foreach (var item in Items.Where(static i => i.IsIncluded))
        {
            if (!LabFormatting.TryParseNonNegative(item.ValueText, out decimal value))
            {
                Error = $"Проверьте значение «{item.RecognizedName}»: нужно неотрицательное число";
                return;
            }

            if (item.NeedsUnitConfirmation)
            {
                Error = $"«{item.RecognizedName}»: единицы на бланке другие. Пересчитайте значение и отметьте флажок или пропустите строку";
                return;
            }

            selected.Add((item.SelectedOption.Indicator!, value));
        }

        if (selected.Count == 0)
        {
            Error = "Не выбрано ни одного показателя";
            return;
        }

        await PersistAsync(selected);
    }

    private async Task PersistAsync(IReadOnlyList<(LabIndicator Indicator, decimal Value)> selected)
    {
        IsBusy = true;
        Error = string.Empty;
        try
        {
            var member = await (await _database.MembersAsync()).GetAsync(_memberId)
                ?? throw new InvalidOperationException("Профиль, для которого распознавали бланк, удалён");
            await LabResultSaver.SaveAsync(_database, member, DateOnly.FromDateTime(Date), selected);
            _imageBytes = null;
            await Dialogs.GoToAsync("..");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось сохранить анализы: {ex}");
            Error = "Не удалось сохранить анализы";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSave() => !IsBusy && HasData;
}
