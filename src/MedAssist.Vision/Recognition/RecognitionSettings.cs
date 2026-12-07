using System.Net;
using System.Net.Sockets;

namespace MedAssist.Vision.Recognition;

public sealed record RecognitionSettings(
    RecognitionProvider Provider,
    string Model,
    string BaseUrl)
{
    public static RecognitionSettings Default { get; } = new(
        RecognitionProvider.Anthropic,
        "claude-opus-5-5",
        "https://api.anthropic.com");

    public IReadOnlyList<string> Validate(string? apiKey)
    {
        var problems = new List<string>();

        if (string.IsNullOrWhiteSpace(Model))
        {
            problems.Add("Укажите модель");
        }

        ValidateBaseUrl(problems);
        ValidateApiKey(problems, apiKey);

        return problems;
    }

    private void ValidateApiKey(List<string> problems, string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            if (Provider == RecognitionProvider.Anthropic)
            {
                problems.Add("Укажите API-ключ");
            }

            return;
        }

        if (!IsValidApiKeyFormat(apiKey.Trim()))
        {
            problems.Add("Некорректный формат API-ключа");
        }
    }

    private static bool IsValidApiKeyFormat(string apiKey)
    {
        foreach (var ch in apiKey)
        {
            if (ch is < '\x21' or > '\x7E')
            {
                return false;
            }
        }

        return true;
    }

    private void ValidateBaseUrl(List<string> problems)
    {
        var trimmed = BaseUrl?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrWhiteSpace(uri.Host)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || trimmed.Contains('?')
            || trimmed.Contains('#'))
        {
            problems.Add("Некорректный адрес API");
            return;
        }

        if (uri.Scheme == Uri.UriSchemeHttp && !IsLocalOrPrivateHost(uri.Host))
        {
            problems.Add("Для внешних адресов нужен https");
        }
    }

    private static bool IsLocalOrPrivateHost(string host)
    {
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (Uri.CheckHostName(host) != UriHostNameType.IPv4
            || !IPAddress.TryParse(host, out var address)
            || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var bytes = address.GetAddressBytes();
        return address.Equals(IPAddress.Loopback)
            || bytes[0] == 10
            || (bytes[0] == 192 && bytes[1] == 168)
            || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31);
    }
}
