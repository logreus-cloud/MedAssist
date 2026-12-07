namespace MedAssist.Core.Labs;

public static class LabDisclaimer
{
    public const string Text =
        "Справочная информация. Референсы зависят от лаборатории и метода. Не является диагнозом — обсудите результаты с врачом.";
}

/// <summary>Интерпретация значений лабораторных показателей относительно референсных границ.</summary>
public static class LabInterpreter
{
    public static LabInterpretation Interpret(LabIndicator indicator, decimal value, Sex sex, int ageYears)
    {
        ArgumentNullException.ThrowIfNull(indicator);

        ReferenceRange? range = FindRange(indicator.Ranges, sex, ageYears);
        if (range is null)
        {
            return new LabInterpretation(
                indicator,
                value,
                LabStatus.Unknown,
                null,
                "нет референса для этого возраста/пола");
        }

        if (range.Low is not null && value < range.Low.Value)
        {
            return new LabInterpretation(indicator, value, LabStatus.Below, range, "ниже нормы");
        }

        if (range.High is not null && value > range.High.Value)
        {
            return new LabInterpretation(indicator, value, LabStatus.Above, range, "выше нормы");
        }

        return new LabInterpretation(indicator, value, LabStatus.Normal, range, "в норме");
    }

    public static int AgeYears(DateOnly birthDate, DateOnly onDate)
    {
        int age = onDate.Year - birthDate.Year;
        // Сравнение месяца и дня, а не AddYears: для 29 февраля AddYears даёт 28 февраля и прибавляет год раньше срока.
        if ((onDate.Month, onDate.Day).CompareTo((birthDate.Month, birthDate.Day)) < 0)
        {
            age--;
        }

        return Math.Max(0, age);
    }

    private static ReferenceRange? FindRange(IReadOnlyList<ReferenceRange> ranges, Sex sex, int ageYears)
    {
        ReferenceRange? fallback = null;
        foreach (var range in ranges)
        {
            if (ageYears < range.MinAgeYears || ageYears > range.MaxAgeYears)
            {
                continue;
            }

            if (range.Sex == sex)
            {
                return range;
            }

            if (range.Sex is null && fallback is null)
            {
                fallback = range;
            }
        }

        return fallback;
    }
}
