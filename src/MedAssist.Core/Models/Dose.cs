namespace MedAssist.Core.Models;

/// <summary>Связь приёма препарата с приёмом пищи.</summary>
public enum MealRelation
{
    Any,
    BeforeMeal,
    WithMeal,
    AfterMeal
}

/// <summary>Распознанное назначение препарата.</summary>
public sealed record Dose(
    string Drug,
    decimal Amount,
    string Unit,
    int TimesPerDay,
    MealRelation Meal,
    int Days);
