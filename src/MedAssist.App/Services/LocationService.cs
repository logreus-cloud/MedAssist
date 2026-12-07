using System.Diagnostics;

namespace MedAssist.App.Services;

/// <summary>Точка на карте в градусах WGS84.</summary>
public readonly record struct GeoPoint(double Lat, double Lon);

public interface ILocationService
{
    /// <summary>Текущее местоположение или null, если разрешения нет или геолокация недоступна.</summary>
    Task<GeoPoint?> GetAsync(CancellationToken ct);
}

public sealed class LocationService : ILocationService
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);

    public async Task<GeoPoint?> GetAsync(CancellationToken ct)
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
                status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
                return null;

            Location? location = await Geolocation.Default.GetLastKnownLocationAsync();
            if (location is null || DateTimeOffset.UtcNow - location.Timestamp > MaxAge)
            {
                var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10));
                location = await Geolocation.Default.GetLocationAsync(request, ct);
            }

            return location is null ? null : new GeoPoint(location.Latitude, location.Longitude);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // FeatureNotSupported, FeatureNotEnabled, PermissionException и прочее — геопозиции нет.
            Debug.WriteLine($"Геолокация недоступна: {ex.Message}");
            return null;
        }
    }
}
