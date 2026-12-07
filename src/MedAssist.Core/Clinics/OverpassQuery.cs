using System.Globalization;

namespace MedAssist.Core.Clinics;

public static class OverpassQuery
{
    public const int MinRadiusMeters = 500;
    public const int MaxRadiusMeters = 20000;

    public static string Build(double lat, double lon, int radiusMeters)
    {
        int radius = Math.Clamp(radiusMeters, MinRadiusMeters, MaxRadiusMeters);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"[out:json][timeout:25];nwr[\"amenity\"~\"^(clinic|hospital|doctors)$\"](around:{radius},{lat},{lon});out center tags 200;");
    }
}
