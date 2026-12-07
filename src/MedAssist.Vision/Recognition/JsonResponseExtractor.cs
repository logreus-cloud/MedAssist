using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace MedAssist.Vision.Recognition;

internal static class JsonResponseExtractor
{
    public static bool TryExtract<T>(
        string raw,
        string requiredProperty,
        Func<JsonElement, T> parseDocument,
        [NotNullWhen(true)] out T? result)
        where T : class
    {
        result = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var cleaned = StripThinkBlocks(raw.Trim());
        var fenced = TryExtractLastCodeFence(cleaned);
        if (fenced is not null && TryParseText(fenced, requiredProperty, parseDocument, out result))
        {
            return true;
        }

        return TryParseText(cleaned, requiredProperty, parseDocument, out result);
    }

    public static string TruncateSafely(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        var length = maxLength;
        if (length > 0 && char.IsHighSurrogate(value[length - 1]))
        {
            length--;
        }

        return value[..length];
    }

    public static bool TryGetPropertyIgnoreCase(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string StripThinkBlocks(string text)
    {
        var current = text;
        while (true)
        {
            var openIndex = current.IndexOf("<think>", StringComparison.OrdinalIgnoreCase);
            if (openIndex < 0)
            {
                break;
            }

            var closeIndex = current.IndexOf("</think>", openIndex + 7, StringComparison.OrdinalIgnoreCase);
            if (closeIndex < 0)
            {
                // Незакрытый блок рассуждений (ответ оборван): всё после <think> — черновик, его не разбираем.
                current = current[..openIndex];
                break;
            }

            current = string.Concat(current.AsSpan(0, openIndex), current.AsSpan(closeIndex + 8));
        }

        return current.Trim();
    }

    private static string? TryExtractLastCodeFence(string text)
    {
        var searchFrom = 0;
        string? lastContent = null;

        while (true)
        {
            var openIndex = text.IndexOf("```", searchFrom, StringComparison.Ordinal);
            if (openIndex < 0)
            {
                break;
            }

            var contentStart = openIndex + 3;
            var closeIndex = text.IndexOf("```", contentStart, StringComparison.Ordinal);
            if (closeIndex < 0)
            {
                break;
            }

            var inner = text[contentStart..closeIndex];
            var newLineIndex = inner.IndexOf('\n');
            if (newLineIndex >= 0 && !inner.AsSpan(0, newLineIndex).Contains('{'))
            {
                inner = inner[(newLineIndex + 1)..];
            }

            lastContent = inner.Trim();
            searchFrom = closeIndex + 3;
        }

        return lastContent;
    }

    private static bool TryParseText<T>(
        string text,
        string requiredProperty,
        Func<JsonElement, T> parseDocument,
        [NotNullWhen(true)] out T? result)
        where T : class
    {
        result = null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return false;
        }

        if (TryParseJsonObject(text[start..(end + 1)], requiredProperty, parseDocument, out result))
        {
            return true;
        }

        var candidates = FindBalancedObjects(text);
        for (var i = candidates.Count - 1; i >= 0; i--)
        {
            if (TryParseJsonObject(candidates[i], requiredProperty, parseDocument, out result))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryParseJsonObject<T>(
        string json,
        string requiredProperty,
        Func<JsonElement, T> parseDocument,
        [NotNullWhen(true)] out T? result)
        where T : class
    {
        result = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && TryGetPropertyIgnoreCase(document.RootElement, requiredProperty, out _))
            {
                result = parseDocument(document.RootElement);
                return true;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static List<string> FindBalancedObjects(string text)
    {
        var objects = new List<string>();
        var starts = new Stack<int>();
        var inString = false;
        var escaped = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (ch == '\\')
                {
                    escaped = true;
                }
                else if (ch == '"' || ch is '\n' or '\r')
                {
                    inString = false;
                }

                continue;
            }

            if (ch == '"')
            {
                inString = true;
            }
            else if (ch == '{')
            {
                starts.Push(i);
            }
            else if (ch == '}' && starts.Count > 0)
            {
                var openIndex = starts.Pop();
                objects.Add(text[openIndex..(i + 1)]);
            }
        }

        return objects;
    }
}
