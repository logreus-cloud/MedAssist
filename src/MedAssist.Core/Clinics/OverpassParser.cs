using System.Text.Json;

namespace MedAssist.Core.Clinics;

public static class OverpassParser
{
    private const string InvalidResponseMessage = "Сервис карты вернул некорректный ответ";
    private const string UnnamedClinic = "Без названия";

    public static IReadOnlyList<Clinic> Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ClinicSearchException(InvalidResponseMessage);
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("elements", out var elements)
                || elements.ValueKind != JsonValueKind.Array)
            {
                throw new ClinicSearchException(InvalidResponseMessage);
            }

            // При таймауте или нехватке памяти Overpass отвечает 200 с пустым списком и полем remark.
            if (doc.RootElement.TryGetProperty("remark", out var remark)
                && remark.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(remark.GetString()))
            {
                throw new ClinicSearchException("Сервис карты не успел обработать запрос, попробуйте ещё раз или уменьшите радиус");
            }

            return ParseElements(elements);
        }
        catch (JsonException ex)
        {
            throw new ClinicSearchException(InvalidResponseMessage, ex);
        }
    }

    private static IReadOnlyList<Clinic> ParseElements(JsonElement elements)
    {
        var clinics = new List<Clinic>();
        var seen = new HashSet<(string OsmType, long OsmId)>();

        foreach (var element in elements.EnumerateArray())
        {
            var clinic = TryParseElement(element);
            if (clinic is null)
            {
                continue;
            }

            if (seen.Add((clinic.OsmType, clinic.OsmId)))
            {
                clinics.Add(clinic);
            }
        }

        return clinics;
    }

    private static Clinic? TryParseElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("type", out var typeProp)
            || typeProp.ValueKind != JsonValueKind.String
            || !element.TryGetProperty("id", out var idProp)
            || !idProp.TryGetInt64(out long osmId))
        {
            return null;
        }

        string? osmType = typeProp.GetString()?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(osmType) || !TryReadCoordinates(element, osmType, out double lat, out double lon))
        {
            return null;
        }

        JsonElement? tags = element.TryGetProperty("tags", out var tagsProp) && tagsProp.ValueKind == JsonValueKind.Object
            ? tagsProp
            : null;

        string name = GetNonEmptyTag(tags, "name") ?? GetNonEmptyTag(tags, "name:ru") ?? UnnamedClinic;
        ClinicKind kind = MapKind(GetNonEmptyTag(tags, "amenity"));
        string? address = BuildAddress(tags);
        string? phone = GetNonEmptyTag(tags, "phone") ?? GetNonEmptyTag(tags, "contact:phone");
        string? website = GetNonEmptyTag(tags, "website") ?? GetNonEmptyTag(tags, "contact:website");
        string? openingHours = GetNonEmptyTag(tags, "opening_hours");
        IReadOnlyList<string> specialities = ParseSpecialities(GetNonEmptyTag(tags, "healthcare:speciality"));

        return new Clinic(osmId, osmType, name, kind, lat, lon, address, phone, website, openingHours, specialities);
    }

    private static bool TryReadCoordinates(JsonElement element, string osmType, out double lat, out double lon)
    {
        lat = 0;
        lon = 0;

        JsonElement source = element;
        if (!string.Equals(osmType, "node", StringComparison.Ordinal))
        {
            if (!element.TryGetProperty("center", out var center) || center.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            source = center;
        }

        return source.TryGetProperty("lat", out var latProp)
            && source.TryGetProperty("lon", out var lonProp)
            && latProp.ValueKind == JsonValueKind.Number
            && lonProp.ValueKind == JsonValueKind.Number
            && latProp.TryGetDouble(out lat)
            && lonProp.TryGetDouble(out lon)
            && !double.IsNaN(lat)
            && !double.IsInfinity(lat)
            && !double.IsNaN(lon)
            && !double.IsInfinity(lon);
    }

    private static ClinicKind MapKind(string? amenity) => amenity?.ToLowerInvariant() switch
    {
        "hospital" => ClinicKind.Hospital,
        "doctors" => ClinicKind.Doctors,
        _ => ClinicKind.Clinic,
    };

    private static string? BuildAddress(JsonElement? tags)
    {
        string? city = GetNonEmptyTag(tags, "addr:city");
        string? street = GetNonEmptyTag(tags, "addr:street");
        string? house = GetNonEmptyTag(tags, "addr:housenumber");

        var parts = new List<string>(3);
        if (city is not null) parts.Add(city);
        if (street is not null) parts.Add(street);
        if (house is not null) parts.Add(house);

        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }

    private static IReadOnlyList<string> ParseSpecialities(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string part in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = part.Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }

    private static string? GetNonEmptyTag(JsonElement? tags, string key)
    {
        if (tags is null
            || !tags.Value.TryGetProperty(key, out var prop)
            || prop.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        string? value = prop.GetString()?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
