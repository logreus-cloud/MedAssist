using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.Core.Models;
using MedAssist.Core.Parsing;

namespace MedAssist.App.ViewModels;

/// <summary>Редактируемая строка распознанного рецепта с живым разбором.</summary>
public sealed partial class PrescriptionLineItem : ObservableObject
{
    private readonly PrescriptionLineParser _parser;
    private readonly Action<PrescriptionLineItem>? _onRemove;
    private ParseResult _result = null!;

    public PrescriptionLineItem(
        PrescriptionLineParser parser,
        string initialText = "",
        Action<PrescriptionLineItem>? onRemove = null)
    {
        ArgumentNullException.ThrowIfNull(parser);
        _parser = parser;
        _onRemove = onRemove;
        Text = initialText ?? string.Empty;
    }

    [ObservableProperty]
    public partial string Text { get; set; }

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
        OnPropertyChanged(nameof(Result));
        OnPropertyChanged(nameof(Dose));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(ProblemsText));
    }

    [RelayCommand]
    private void Remove() => _onRemove?.Invoke(this);
}
