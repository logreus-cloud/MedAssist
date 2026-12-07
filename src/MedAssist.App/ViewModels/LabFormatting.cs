using System.Globalization;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;

namespace MedAssist.App.ViewModels;

/// <summary>Форматирование значений, норм и статусов анализов для экрана.</summary>
public static class LabFormatting
{
    /// <summary>Возраст, по которому выбираются нормы, если дата рождения не указана: взрослые нормы.</summary>
    public const int AdultFallbackAge = 30;

    public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static readonly Color NormalColor = Color.FromArgb("#0aac23");
    public static readonly Color OutOfRangeColor = Color.FromArgb("#fbb315");
    public static readonly Color UnknownColor = Color.FromArgb("#9c9c9c");

    public static string Value(decimal value) => value.ToString("0.###", Ru);

    public static string ValueWithUnit(decimal value, string unit) => $"{Value(value)} {unit}".Trim();

    public static string Range(ReferenceRange? range, string unit)
    {
        if (range is null)
            return "норма не задана";

        string text = (range.Low, range.High) switch
        {
            ({ } low, { } high) => $"{Value(low)}–{Value(high)}",
            (null, { } high) => $"до {Value(high)}",
            ({ } low, null) => $"от {Value(low)}",
            _ => "не задана",
        };
        return $"норма: {text} {unit}".TrimEnd();
    }

    public static Color StatusColor(LabStatus status) => status switch
    {
        LabStatus.Normal => NormalColor,
        LabStatus.Below or LabStatus.Above => OutOfRangeColor,
        _ => UnknownColor,
    };

    public static int AgeFor(MemberProfile member, DateOnly onDate) =>
        member.BirthDate is { } birth ? LabInterpreter.AgeYears(birth, onDate) : AdultFallbackAge;

    public static LabInterpretation? Interpret(LabResult result, MemberProfile member)
    {
        LabIndicator? indicator = LabCatalog.Find(result.IndicatorCode);
        return indicator is null
            ? null
            : LabInterpreter.Interpret(indicator, result.Value, member.Sex, AgeFor(member, result.Date));
    }

    /// <summary>Разбирает число с запятой или точкой; ноль допустим (например, СРБ 0), отрицательные нет.</summary>
    public static bool TryParseNonNegative(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string normalized = text.Trim().Replace(',', '.');
        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && value >= 0;
    }
}
