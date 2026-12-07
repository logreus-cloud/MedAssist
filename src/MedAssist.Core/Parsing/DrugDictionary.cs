namespace MedAssist.Core.Parsing;

/// <summary>Словарь препаратов с нечётким поиском по расстоянию Левенштейна.</summary>
public sealed class DrugDictionary
{
    private readonly IReadOnlyList<(string Canonical, string Normalized)> _entries;

    /// <summary>Демо-словарь распространённых МНН.</summary>
    public static DrugDictionary Demo { get; } = new([
        "Амоксициллин",
        "Ибупрофен",
        "Парацетамол",
        "Омепразол",
        "Метформин",
        "Лоратадин",
        "Азитромицин",
        "Цетиризин",
        "Аторвастатин",
        "Амлодипин"
    ]);

    public DrugDictionary(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _entries = names
            .Where(static n => !string.IsNullOrWhiteSpace(n))
            .Select(static n => n.Trim())
            .Select(static n => (Canonical: n, Normalized: n.ToLowerInvariant()))
            .ToArray();
    }

    /// <summary>Возвращает ближайшее каноническое название или null при дистанции больше maxDistance.</summary>
    public string? Match(string word, int maxDistance = 2)
    {
        if (string.IsNullOrWhiteSpace(word) || maxDistance < 0)
            return null;

        string needle = word.Trim().ToLowerInvariant();
        string? bestMatch = null;
        int bestDistance = int.MaxValue;

        foreach (var (canonical, normalized) in _entries)
        {
            int distance = Levenshtein(needle, normalized);
            if (distance <= maxDistance && (bestMatch is null || distance < bestDistance))
            {
                bestDistance = distance;
                bestMatch = canonical;
                if (distance == 0)
                    break;
            }
        }

        return bestMatch;
    }

    /// <summary>Вычисляет расстояние Левенштейна между двумя строками.</summary>
    public static int Levenshtein(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        int[] prev = new int[b.Length + 1];
        int[] curr = new int[b.Length + 1];

        for (int j = 0; j <= b.Length; j++)
            prev[j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(prev[j] + 1, curr[j - 1] + 1), prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[b.Length];
    }
}
