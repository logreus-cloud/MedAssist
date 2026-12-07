using System.Text.Json;

namespace MedAssist.Vision.Recognition;

public static class RecognitionResponseParser
{
    internal const string UnexpectedFormatMessage =
        "Модель вернула ответ в неожиданном формате. Попробуйте ещё раз или выберите другую модель.";

    private const int MaxLines = 30;
    private const int MaxLineLength = 300;

    public static RecognitionResult Parse(string raw)
    {
        if (JsonResponseExtractor.TryExtract(raw, "lines", ParseDocument, out var result))
        {
            return result;
        }

        throw new RecognitionException(UnexpectedFormatMessage);
    }

    internal static string TruncateSafely(string value, int maxLength) =>
        JsonResponseExtractor.TruncateSafely(value, maxLength);

    private static RecognitionResult ParseDocument(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !JsonResponseExtractor.TryGetPropertyIgnoreCase(root, "lines", out var linesElement)
            || linesElement.ValueKind != JsonValueKind.Array)
        {
            throw new RecognitionException(UnexpectedFormatMessage);
        }

        var lines = new List<RecognizedLine>();
        foreach (var item in linesElement.EnumerateArray())
        {
            if (lines.Count >= MaxLines)
            {
                break;
            }

            var parsed = ParseLine(item);
            if (parsed is not null)
            {
                lines.Add(parsed);
            }
        }

        return new RecognitionResult(lines);
    }

    private static RecognizedLine? ParseLine(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !JsonResponseExtractor.TryGetPropertyIgnoreCase(item, "text", out var textElement)
            || textElement.ValueKind != JsonValueKind.String)
        {
            throw new RecognitionException(UnexpectedFormatMessage);
        }

        var text = textElement.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        text = TruncateSafely(text, MaxLineLength);

        double? confidence = null;
        if (JsonResponseExtractor.TryGetPropertyIgnoreCase(item, "confidence", out var confidenceElement)
            && confidenceElement.ValueKind == JsonValueKind.Number
            && confidenceElement.TryGetDouble(out var rawConfidence)
            && !double.IsNaN(rawConfidence)
            && !double.IsInfinity(rawConfidence))
        {
            confidence = Math.Clamp(rawConfidence, 0.0, 1.0);
        }

        return new RecognizedLine(text, confidence);
    }
}
