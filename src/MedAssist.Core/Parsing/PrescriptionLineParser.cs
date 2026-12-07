using System.Globalization;
using System.Text.RegularExpressions;
using MedAssist.Core.Models;

namespace MedAssist.Core.Parsing;

/// <summary>Результат разбора одной строки назначения.</summary>
public sealed record ParseResult(Dose? Dose, IReadOnlyList<string> Problems)
{
    public bool IsComplete => Dose is not null && Problems.Count == 0;
}

/// <summary>Разбирает текстовую строку назначения на структурированную дозировку.</summary>
public sealed partial class PrescriptionLineParser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private readonly DrugDictionary _dictionary;

    public PrescriptionLineParser(DrugDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        _dictionary = dictionary;
    }

    /// <summary>Разбирает строку рецепта, фиксируя найденные проблемы.</summary>
    public ParseResult Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return new ParseResult(null, ["пустая строка"]);

        var problems = new List<string>();
        string drug = ParseDrug(line, problems);
        (decimal amount, string unit) = ParseAmount(line, problems);
        int timesPerDay = ParseFrequency(line, problems);
        MealRelation meal = ParseMeal(line);
        int days = ParseDays(line, problems);

        var dose = new Dose(drug, amount, unit, timesPerDay, meal, days);
        return new ParseResult(dose, problems);
    }

    private string ParseDrug(string line, List<string> problems)
    {
        Match match = FirstWordRegex().Match(line);
        string raw = match.Success ? match.Groups[1].Value : string.Empty;
        string? matched = _dictionary.Match(raw);
        if (matched is not null)
            return matched;

        problems.Add("препарат не распознан");
        return raw;
    }

    private static (decimal Amount, string Unit) ParseAmount(string line, List<string> problems)
    {
        Match match = AmountRegex().Match(line);
        if (!match.Success)
        {
            problems.Add("количество не распознано");
            return (0m, string.Empty);
        }

        string rawNumber = match.Groups[1].Value.Replace(',', '.');
        if (!decimal.TryParse(rawNumber, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount) || amount <= 0m)
        {
            problems.Add("количество не распознано");
            return (0m, string.Empty);
        }

        string unit = NormalizeUnit(match.Groups[2].Value);
        return (amount, unit);
    }

    private static string NormalizeUnit(string rawUnit)
    {
        string lower = rawUnit.ToLowerInvariant().TrimEnd('.');
        return lower switch
        {
            "таб" or "табл" => "таб.",
            "капс" => "капс.",
            "мл" => "мл",
            "кап" or "капли" => "кап.",
            _ => rawUnit
        };
    }

    private static int ParseFrequency(string line, List<string> problems)
    {
        Match match = FrequencyRegex().Match(line);
        if (match.Success && int.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out int times) && times > 0)
            return times;

        problems.Add("частота приёма не распознана");
        return 0;
    }

    private static MealRelation ParseMeal(string line)
    {
        if (BeforeMealRegex().IsMatch(line)) return MealRelation.BeforeMeal;
        if (WithMealRegex().IsMatch(line)) return MealRelation.WithMeal;
        if (AfterMealRegex().IsMatch(line)) return MealRelation.AfterMeal;
        return MealRelation.Any;
    }

    private static int ParseDays(string line, List<string> problems)
    {
        Match match = DaysRegex().Match(line);
        if (match.Success && int.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out int days) && days > 0)
            return days;

        problems.Add("длительность курса не распознана");
        return 0;
    }

    [GeneratedRegex(@"^\s*([^\s,;]+)", Options)]
    private static partial Regex FirstWordRegex();

    [GeneratedRegex(@"(?<![\p{L}\d.,/\-+])(\d+(?:[.,]\d+)?)\s*(табл\.?|таб\.?|капс\.?|мл\.?|капли\.?|кап\.?)(?=\s|$|[,;.)])", Options)]
    private static partial Regex AmountRegex();

    [GeneratedRegex(@"(?<![\p{L}\d.,/\-+])(\d+)\s*(?:р[/\\]д\.?|[хx]/д\.?|раз(?:а)?\s+в\s+(?:день|сутки))(?=\s|$|[,;.)])", Options)]
    private static partial Regex FrequencyRegex();

    [GeneratedRegex(@"(?:^|(?<=[\s,;(]))до\s+еды(?=\s|$|[,;.)])", Options)]
    private static partial Regex BeforeMealRegex();

    [GeneratedRegex(@"(?:^|(?<=[\s,;(]))(?:во\s+время\s+еды|с\s+едой)(?=\s|$|[,;.)])", Options)]
    private static partial Regex WithMealRegex();

    [GeneratedRegex(@"(?:^|(?<=[\s,;(]))после\s+еды(?=\s|$|[,;.)])", Options)]
    private static partial Regex AfterMealRegex();

    [GeneratedRegex(@"(?<![\p{L}\d.,/\-+])(\d+)\s*(?:дней|дня|день|дн\.?)(?=\s|$|[,;.)])", Options)]
    private static partial Regex DaysRegex();
}
