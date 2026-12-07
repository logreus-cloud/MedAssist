namespace MedAssist.Core.Clinics;

public enum ClinicKind
{
    Clinic,
    Hospital,
    Doctors,
}

public static class ClinicKindText
{
    public static string ToDisplay(ClinicKind kind) => kind switch
    {
        ClinicKind.Clinic => "Поликлиника/клиника",
        ClinicKind.Hospital => "Больница",
        ClinicKind.Doctors => "Частный кабинет",
        _ => "Медучреждение",
    };
}

public sealed record Clinic(
    long OsmId,
    string OsmType,
    string Name,
    ClinicKind Kind,
    double Lat,
    double Lon,
    string? Address,
    string? Phone,
    string? Website,
    string? OpeningHours,
    IReadOnlyList<string> Specialities)
{
    private const double EarthRadiusKm = 6371.0;

    public double DistanceKmTo(double lat, double lon)
    {
        double dLat = DegreesToRadians(lat - Lat);
        double dLon = DegreesToRadians(lon - Lon);
        double lat1 = DegreesToRadians(Lat);
        double lat2 = DegreesToRadians(lat);

        double sinLat = Math.Sin(dLat / 2.0);
        double sinLon = Math.Sin(dLon / 2.0);
        double a = (sinLat * sinLat) + (Math.Cos(lat1) * Math.Cos(lat2) * sinLon * sinLon);
        double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
        return EarthRadiusKm * c;
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
}

public static class Specialities
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["general"] = "Терапия",
        ["paediatrics"] = "Педиатрия",
        ["gynaecology"] = "Гинекология",
        ["dentistry"] = "Стоматология",
        ["ophthalmology"] = "Офтальмология",
        ["otolaryngology"] = "Оториноларингология",
        ["cardiology"] = "Кардиология",
        ["neurology"] = "Неврология",
        ["dermatology"] = "Дерматология",
        ["surgery"] = "Хирургия",
        ["orthopaedics"] = "Ортопедия",
        ["urology"] = "Урология",
        ["endocrinology"] = "Эндокринология",
        ["gastroenterology"] = "Гастроэнтерология",
        ["psychiatry"] = "Психиатрия",
        ["radiology"] = "Рентгенология",
    };

    public static IReadOnlyDictionary<string, string> Known => Map;

    public static string ToDisplay(string osm)
    {
        if (string.IsNullOrWhiteSpace(osm))
        {
            return string.Empty;
        }

        string trimmed = osm.Trim();
        return Map.TryGetValue(trimmed, out string? display) ? display : trimmed;
    }
}
