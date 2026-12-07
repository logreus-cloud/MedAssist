using System.Globalization;
using System.Text.Json;

namespace MedAssist.Vision.Recognition;

public static class LabRecognitionResponseParser
{
    private const int MaxItems = 60;
    private const int MaxNameLength = 200;
    private const int MaxUnitLength = 50;

    private const NumberStyles DecimalStringStyles =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    public static LabRecognitionResult Parse(string raw)
    {
        if (JsonResponseExtractor.TryExtract(raw, "items", ParseDocument, out var result))
        {
            return result;
        }

        throw new RecognitionException(RecognitionResponseParser.UnexpectedFormatMessage);
    }

    private static LabRecognitionResult ParseDocument(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !JsonResponseExtractor.TryGetPropertyIgnoreCase(root, "items", out var itemsElement)
            || itemsElement.ValueKind != JsonValueKind.Array)
        {
            throw new RecognitionException(RecognitionResponseParser.UnexpectedFormatMessage);
        }

        DateOnly? date = TryParseDate(root);
        var items = new List<RecognizedLabItem>();

        foreach (var element in itemsElement.EnumerateArray())
        {
            if (items.Count >= MaxItems)
            {
                break;
            }

            var parsed = TryParseItem(element);
            if (parsed is not null)
            {
                items.Add(parsed);
            }
        }

        return new LabRecognitionResult(date, items);
    }

    private static DateOnly? TryParseDate(JsonElement root)
    {
        if (!JsonResponseExtractor.TryGetPropertyIgnoreCase(root, "date", out var dateElement)
            || dateElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? text = dateElement.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return DateOnly.TryParseExact(
            text,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed)
            ? parsed
            : null;
    }

    private static RecognizedLabItem? TryParseItem(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !JsonResponseExtractor.TryGetPropertyIgnoreCase(element, "name", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String
            || !JsonResponseExtractor.TryGetPropertyIgnoreCase(element, "value", out var valueElement))
        {
            return null;
        }

        string? name = nameElement.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name) || !TryParseDecimalValue(valueElement, out decimal value))
        {
            return null;
        }

        name = JsonResponseExtractor.TruncateSafely(name, MaxNameLength);

        string unit = string.Empty;
        if (JsonResponseExtractor.TryGetPropertyIgnoreCase(element, "unit", out var unitElement)
            && unitElement.ValueKind == JsonValueKind.String)
        {
            string? rawUnit = unitElement.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(rawUnit))
            {
                unit = JsonResponseExtractor.TruncateSafely(rawUnit, MaxUnitLength);
            }
        }

        double? confidence = TryParseConfidence(element);
        return new RecognizedLabItem(name, value, unit, confidence);
    }

    private static bool TryParseDecimalValue(JsonElement element, out decimal value)
    {
        value = 0m;
        if (element.ValueKind == JsonValueKind.Number)
        {
            if (element.TryGetDecimal(out value))
            {
                return true;
            }

            return decimal.TryParse(
                element.GetRawText(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        string? raw = element.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string normalized = raw.Replace(',', '.');
        return decimal.TryParse(normalized, DecimalStringStyles, CultureInfo.InvariantCulture, out value);
    }

    private static double? TryParseConfidence(JsonElement element)
    {
        if (JsonResponseExtractor.TryGetPropertyIgnoreCase(element, "confidence", out var confidenceElement)
            && confidenceElement.ValueKind == JsonValueKind.Number
            && confidenceElement.TryGetDouble(out var rawConfidence)
            && !double.IsNaN(rawConfidence)
            && !double.IsInfinity(rawConfidence))
        {
            return Math.Clamp(rawConfidence, 0.0, 1.0);
        }

        return null;
    }
}
