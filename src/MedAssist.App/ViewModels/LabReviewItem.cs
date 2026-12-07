using CommunityToolkit.Mvvm.ComponentModel;
using MedAssist.Core.Labs;
using MedAssist.Vision.Recognition;

namespace MedAssist.App.ViewModels;

/// <summary>Одна распознанная строка бланка на экране проверки.</summary>
public sealed partial class LabReviewItem : ObservableObject
{
    public LabReviewItem(RecognizedLabItem recognized, IReadOnlyList<IndicatorOption> options)
    {
        RecognizedName = recognized.Name;
        RecognizedUnit = recognized.Unit;
        IsLowConfidence = recognized.IsLowConfidence;
        Options = options;
        _valueText = LabFormatting.Value(recognized.Value);

        LabIndicator? match = LabCatalog.Find(recognized.Name);
        _selectedOption = match is null
            ? IndicatorOption.Skip
            : options.FirstOrDefault(o => o.Indicator?.Code == match.Code) ?? IndicatorOption.Skip;
        IsUnmatched = match is null;
    }

    public string RecognizedName { get; }

    public string RecognizedUnit { get; }

    public bool IsLowConfidence { get; }

    public bool IsUnmatched { get; }

    public IReadOnlyList<IndicatorOption> Options { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnitWarning), nameof(HasUnitWarning), nameof(IsIncluded), nameof(NeedsUnitConfirmation))]
    private IndicatorOption _selectedOption;

    [ObservableProperty]
    private string _valueText;

    /// <summary>Пользователь подтвердил, что значение указано в единицах справочника (или пересчитал его).</summary>
    [ObservableProperty]
    private bool _unitsConfirmed;

    public bool NeedsUnitConfirmation => IsIncluded && HasUnitWarning && !UnitsConfirmed;

    public bool IsIncluded => SelectedOption.Indicator is not null;

    public string UnitWarning =>
        SelectedOption.Indicator is { } indicator && !UnitsMatch(indicator.Unit, RecognizedUnit)
            ? $"На бланке: {RecognizedUnit}, в справочнике: {indicator.Unit}. Пересчитайте значение в {indicator.Unit} и отметьте флажок."
            : string.Empty;

    public bool HasUnitWarning => UnitWarning.Length > 0;

    private static bool UnitsMatch(string catalogUnit, string recognizedUnit)
    {
        if (string.IsNullOrWhiteSpace(recognizedUnit))
            return true;

        static string Normalize(string unit) =>
            new string(unit.Where(static c => !char.IsWhiteSpace(c)).ToArray())
                .Replace('х', 'x').Replace('*', 'x').Replace('×', 'x').ToLowerInvariant();

        return Normalize(catalogUnit) == Normalize(recognizedUnit);
    }
}
