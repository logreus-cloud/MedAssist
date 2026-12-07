namespace MedAssist.Core.Models;

/// <summary>Конкретный запланированный приём препарата.</summary>
public sealed record DoseIntake(
    string Drug,
    decimal Amount,
    string Unit,
    DateTime At,
    MealRelation Meal);
