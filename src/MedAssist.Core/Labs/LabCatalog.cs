using System.Text;
using MedAssist.Core.Parsing;

namespace MedAssist.Core.Labs;

/// <summary>Справочник базовых лабораторных показателей и взрослых референсных интервалов.</summary>
public static class LabCatalog
{
    private const int MinFuzzyLength = 6;
    private const int MaxFuzzyDistance = 2;
    private const int AdultMinAge = 18;
    private const int AdultMaxAge = 120;

    private static readonly IReadOnlyList<LabIndicator> Indicators = BuildIndicators();
    private static readonly IReadOnlyList<(LabIndicator Indicator, string NormalizedKey)> SearchIndex = BuildSearchIndex(Indicators);

    public static IReadOnlyList<LabIndicator> All => Indicators;

    public static LabIndicator? Find(string nameOrCode)
    {
        if (string.IsNullOrWhiteSpace(nameOrCode))
        {
            return null;
        }

        string normalized = Normalize(nameOrCode);
        if (normalized.Length == 0)
        {
            return null;
        }

        foreach (var (indicator, key) in SearchIndex)
        {
            if (string.Equals(normalized, key, StringComparison.Ordinal))
            {
                return indicator;
            }
        }

        return normalized.Length >= MinFuzzyLength ? FindFuzzy(normalized) : null;
    }

    private static LabIndicator? FindFuzzy(string normalized)
    {
        LabIndicator? bestIndicator = null;
        int bestDistance = int.MaxValue;

        foreach (var (indicator, key) in SearchIndex)
        {
            if (key.Length < MinFuzzyLength)
            {
                continue;
            }

            int distance = DrugDictionary.Levenshtein(normalized, key);
            if (distance <= MaxFuzzyDistance && distance < bestDistance)
            {
                bestDistance = distance;
                bestIndicator = indicator;
                if (distance == 1)
                {
                    break;
                }
            }
        }

        return bestIndicator;
    }

    private static IReadOnlyList<(LabIndicator Indicator, string NormalizedKey)> BuildSearchIndex(
        IReadOnlyList<LabIndicator> indicators)
    {
        var index = new List<(LabIndicator, string)>();
        foreach (var indicator in indicators)
        {
            index.Add((indicator, Normalize(indicator.Code)));
            index.Add((indicator, Normalize(indicator.Name)));
            foreach (var alias in indicator.Aliases)
            {
                string normalizedAlias = Normalize(alias);
                if (normalizedAlias.Length > 0)
                {
                    index.Add((indicator, normalizedAlias));
                }
            }
        }

        return index;
    }

    private static string Normalize(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (char ch in value)
        {
            if (char.IsWhiteSpace(ch) || ch is '.' or '-' or '–' or '—')
            {
                continue;
            }

            sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    private static IReadOnlyList<LabIndicator> BuildIndicators() =>
    [
        new(
            "HGB", "Гемоглобин", ["HB", "Hb", "гемоглобин общий"], "г/л",
            "Белок эритроцитов, который переносит кислород от лёгких к тканям.",
            [AdultRange(Sex.Male, 130m, 170m), AdultRange(Sex.Female, 120m, 150m)]),
        new(
            "RBC", "Эритроциты", ["эритроциты (RBC)"], "×10¹²/л",
            "Красные клетки крови, доставляющие кислород органам и уносящие углекислый газ.",
            [AdultRange(Sex.Male, 4.3m, 5.7m), AdultRange(Sex.Female, 3.8m, 5.1m)]),
        new(
            "WBC", "Лейкоциты", ["лейкоциты (WBC)"], "×10⁹/л",
            "Клетки иммунной системы, участвующие в защите организма от инфекций и воспаления.",
            [AdultRange(null, 4.0m, 9.0m)]),
        new(
            "PLT", "Тромбоциты", ["тромбоциты (PLT)"], "×10⁹/л",
            "Кровяные пластинки, обеспечивающие свёртывание крови и остановку кровотечений.",
            [AdultRange(null, 150m, 400m)]),
        new(
            "ESR", "СОЭ", ["скорость оседания эритроцитов"], "мм/ч",
            "Неспецифический показатель, отражающий, как быстро эритроциты оседают в пробирке; часто меняется при воспалении.",
            [AdultRange(Sex.Male, 0m, 15m), AdultRange(Sex.Female, 0m, 20m)]),
        new(
            "GLU", "Глюкоза", ["глюкоза крови", "глюкоза натощак", "GLU"], "ммоль/л",
            "Основной источник энергии для клеток; уровень в крови регулирует инсулин.",
            [AdultRange(null, 3.9m, 6.0m)]),
        new(
            "CHOL", "Холестерин общий", ["холестерин", "CHOL"], "ммоль/л",
            "Липид, участвующий в построении клеточных мембран и синтезе гормонов; показатель отражает суммарный уровень холестерина в крови.",
            [AdultRange(null, null, 5.2m)]),
        new(
            "ALT", "АЛТ", ["аланинаминотрансфераза", "ALT", "АлАТ"], "Ед/л",
            "Фермент, содержащийся преимущественно в клетках печени и участвующий в обмене аминокислот.",
            [AdultRange(Sex.Male, null, 41m), AdultRange(Sex.Female, null, 33m)]),
        new(
            "AST", "АСТ", ["аспартатаминотрансфераза", "AST", "АсАТ"], "Ед/л",
            "Фермент обмена аминокислот, присутствующий в печени, сердечной и скелетных мышцах.",
            [AdultRange(Sex.Male, null, 40m), AdultRange(Sex.Female, null, 32m)]),
        new(
            "CREA", "Креатинин", ["CREA"], "мкмоль/л",
            "Продукт распада креатина из мышечной ткани, который выводится почками и используется для оценки их фильтрационной функции.",
            [AdultRange(Sex.Male, 62m, 106m), AdultRange(Sex.Female, 44m, 80m)]),
        new(
            "TSH", "ТТГ", ["тиреотропный гормон", "TSH"], "мМЕ/л",
            "Гормон гипофиза, который управляет работой щитовидной железы.",
            [AdultRange(null, 0.4m, 4.0m)]),
        new(
            "FERR", "Ферритин", ["FERR"], "нг/мл",
            "Белок, который хранит железо в тканях и отражает его запасы в организме.",
            [AdultRange(Sex.Male, 30m, 400m), AdultRange(Sex.Female, 13m, 150m)]),
        new(
            "VITD", "Витамин D", ["25-OH витамин D", "25(OH)D", "витамин D 25-OH"], "нг/мл",
            "Жирорастворимый витамин, регулирующий обмен кальция и фосфора и поддерживающий прочность костной ткани.",
            [AdultRange(null, 30m, 100m)]),
        new(
            "HBA1C", "Гликированный гемоглобин", ["HbA1c", "гликогемоглобин"], "%",
            "Доля гемоглобина, связанного с глюкозой; отражает средний уровень сахара крови за последние 2–3 месяца.",
            [AdultRange(null, 4.0m, 6.0m)]),
        new(
            "CRP", "С-реактивный белок", ["СРБ", "CRP"], "мг/л",
            "Белок острой фазы, вырабатываемый печенью; его концентрация быстро растёт при воспалительных процессах.",
            [AdultRange(null, null, 5m)]),
    ];

    private static ReferenceRange AdultRange(Sex? sex, decimal? low, decimal? high) =>
        new(sex, AdultMinAge, AdultMaxAge, low, high);
}
