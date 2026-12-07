using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.Core.Models;
using MedAssist.Core.Parsing;
using MedAssist.Vision.Recognition;

namespace MedAssist.App.ViewModels;

/// <summary>Редактируемая строка распознанного рецепта с живым разбором.</summary>
public sealed partial class PrescriptionLineItem : ObservableObject
{
    private readonly PrescriptionLineParser _parser;
    private readonly Action<PrescriptionLineItem>? _onRemove;
    private ParseResult _result = null!;
    private readonly bool _isInitialized;

    public PrescriptionLineItem(
        PrescriptionLineParser parser,
        string initialText = "",
        Action<PrescriptionLineItem>? onRemove = null,
        double? confidence = null,
        bool isEditable = true)
    {
        ArgumentNullException.ThrowIfNull(parser);
        _parser = parser;
        _onRemove = onRemove;
        Confidence = confidence;
        IsLowConfidence = confidence is < RecognizedLine.LowConfidenceThreshold;
        IsEditable = isEditable;
        Text = initialText ?? string.Empty;
        _isInitialized = true;
    }

    [ObservableProperty]
    public partial string Text { get; set; }

    public double? Confidence { get; }

    [ObservableProperty]
    public partial bool IsLowConfidence { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial bool IsEditable { get; set; }

    public ParseResult Result => _result;

    public Dose? Dose => _result.Dose;

    public bool IsComplete => _result.IsComplete;

    public bool HasProblems => !_result.IsComplete;

    public string Summary => _result.IsComplete && _result.Dose is not null
        ? DisplayText.FormatDose(_result.Dose)
        : string.Empty;

    public string ProblemsText => _result.IsComplete
        ? string.Empty
        : string.Join("; ", _result.Problems);

    partial void OnTextChanged(string value)
    {
        _result = _parser.Parse(value ?? string.Empty);
        if (_isInitialized && IsLowConfidence)
            IsLowConfidence = false;

        OnPropertyChanged(nameof(Result));
        OnPropertyChanged(nameof(Dose));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(ProblemsText));
    }

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void Remove() => _onRemove?.Invoke(this);

    private bool CanRemove() => IsEditable;
}
