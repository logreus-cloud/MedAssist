namespace MedAssist.App.ViewModels;

/// <summary>Строка результата анализа в списке.</summary>
public sealed record LabRow(
    Guid Id,
    string Code,
    string Name,
    string ValueText,
    string StatusText,
    Color StatusColor,
    string RangeText);

/// <summary>Результаты одного дня.</summary>
public sealed class LabDateGroup : List<LabRow>
{
    public LabDateGroup(string title, IEnumerable<LabRow> rows)
        : base(rows)
    {
        Title = title;
    }

    public string Title { get; }
}
