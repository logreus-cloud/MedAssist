using MedAssist.Core.Models;

namespace MedAssist.App.ViewModels;

/// <summary>Строка одного запланированного приёма для списка расписания.</summary>
public sealed class IntakeRow
{
    public IntakeRow(DoseIntake intake)
    {
        ArgumentNullException.ThrowIfNull(intake);
        Intake = intake;
        DisplayLine = DisplayText.FormatIntakeRow(intake);
    }

    public DoseIntake Intake { get; }

    public string DisplayLine { get; }
}

/// <summary>Группа приёмов за один календарный день.</summary>
public sealed class IntakeDayGroup : List<IntakeRow>
{
    public IntakeDayGroup(DateOnly date, IEnumerable<IntakeRow> items)
        : base(items)
    {
        Date = date;
        Header = DisplayText.FormatDayHeader(date);
    }

    public DateOnly Date { get; }

    public string Header { get; }
}
