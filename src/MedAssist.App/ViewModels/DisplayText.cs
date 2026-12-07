using System.Globalization;
using MedAssist.Core.Models;

namespace MedAssist.App.ViewModels;

/// <summary>Форматирование дозировок, дат и времени для русского интерфейса.</summary>
public static class DisplayText
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    public static string FormatMeal(MealRelation meal) => meal switch
    {
        MealRelation.BeforeMeal => "до еды",
        MealRelation.WithMeal => "во время еды",
        MealRelation.AfterMeal => "после еды",
        _ => "независимо от еды"
    };

    public static string FormatAmount(decimal amount) =>
        amount.ToString("0.##", RuCulture);

    public static string FormatDose(Dose dose)
    {
        ArgumentNullException.ThrowIfNull(dose);
        string amount = FormatAmount(dose.Amount);
        string unitPart = string.IsNullOrWhiteSpace(dose.Unit) ? amount : $"{amount} {dose.Unit}";
        return $"{dose.Drug} · {unitPart} · {dose.TimesPerDay} р/д · {FormatMeal(dose.Meal)} · {dose.Days} дн.";
    }

    public static string FormatDayHeader(DateOnly date) =>
        date.ToString("ddd, dd MMM", RuCulture).ToLower(RuCulture).TrimEnd('.');

    public static string FormatTime(DateTime at) =>
        at.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string FormatIntakeRow(DoseIntake intake)
    {
        ArgumentNullException.ThrowIfNull(intake);
        string amount = FormatAmount(intake.Amount);
        string unitPart = string.IsNullOrWhiteSpace(intake.Unit) ? amount : $"{amount} {intake.Unit}";
        return $"{FormatTime(intake.At)} {intake.Drug} {unitPart} — {FormatMeal(intake.Meal)}";
    }
}
