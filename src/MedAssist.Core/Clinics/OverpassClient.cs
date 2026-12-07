using System.Net;

namespace MedAssist.Core.Clinics;

public sealed class ClinicSearchException : Exception
{
    public ClinicSearchException(string message)
        : base(message)
    {
    }

    public ClinicSearchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class OverpassClient
{
    public const string DefaultEndpoint = "https://overpass-api.de/api/interpreter";

    private const string UserAgentValue = "MedAssistDemo/1.0";
    private const string OverloadedMessage = "Сервис карты перегружен, попробуйте через минуту";
    private const string LoadFailedMessage = "Не удалось загрузить поликлиники";

    private readonly HttpClient _http;
    private readonly string _endpoint;

    public OverpassClient(HttpClient http, string endpoint = DefaultEndpoint)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("Адрес Overpass API должен быть абсолютным http(s) URL", nameof(endpoint));
        }

        _http = http;
        _endpoint = endpoint.Trim();
    }

    public async Task<IReadOnlyList<Clinic>> SearchAsync(
        double lat,
        double lon,
        int radiusMeters,
        CancellationToken ct = default)
    {
        string query = OverpassQuery.Build(lat, lon, radiusMeters);
        string body = await SendQueryAsync(query, ct);
        return OverpassParser.Parse(body);
    }

    public static IReadOnlyList<Clinic> Filter(
        IEnumerable<Clinic> clinics,
        ClinicKind? kind,
        string? speciality,
        double lat,
        double lon)
    {
        ArgumentNullException.ThrowIfNull(clinics);

        string? trimmedSpeciality = string.IsNullOrWhiteSpace(speciality) ? null : speciality.Trim();

        return clinics
            .Where(c => kind is null || c.Kind == kind.Value)
            .Where(c => trimmedSpeciality is null || HasSpeciality(c, trimmedSpeciality))
            .OrderBy(c => c.DistanceKmTo(lat, lon))
            .ToArray();
    }

    private async Task<string> SendQueryAsync(string query, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("data", query)]),
        };
        request.Headers.UserAgent.ParseAdd(UserAgentValue);

        try
        {
            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.GatewayTimeout)
                {
                    throw new ClinicSearchException(OverloadedMessage);
                }

                throw new ClinicSearchException(LoadFailedMessage);
            }

            return await response.Content.ReadAsStringAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (ClinicSearchException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            throw new ClinicSearchException(LoadFailedMessage, ex);
        }
    }

    private static bool HasSpeciality(Clinic clinic, string speciality)
    {
        foreach (string item in clinic.Specialities)
        {
            if (string.Equals(item, speciality, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Specialities.ToDisplay(item), speciality, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
