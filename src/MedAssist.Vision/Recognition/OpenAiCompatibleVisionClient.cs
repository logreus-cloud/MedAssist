using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MedAssist.Vision.Recognition;

public sealed class OpenAiCompatibleVisionClient : IVisionModelClient
{
    private const int MaxErrorMessageLength = 200;
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private const int MaxErrorBodyBytes = 64 * 1024;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(120);

    private readonly RecognitionSettings _settings;
    private readonly string? _apiKey;
    private readonly HttpClient _httpClient;
    private readonly string _endpointUrl;
    private readonly string _host;

    /// <remarks>
    /// Для работы полного 120-секундного таймаута у передаваемого <paramref name="httpClient"/>
    /// следует задать <see cref="Timeout.InfiniteTimeSpan"/> или значение не меньше 120 секунд.
    /// </remarks>
    public OpenAiCompatibleVisionClient(
        RecognitionSettings settings,
        string? apiKey,
        HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(httpClient);

        if (settings.Provider != RecognitionProvider.OpenAiCompatible)
        {
            throw new RecognitionException("Настройки не соответствуют OpenAI-совместимому провайдеру");
        }

        var problems = settings.Validate(apiKey);
        if (problems.Count > 0)
        {
            throw new RecognitionException(string.Join("; ", problems));
        }

        _settings = settings;
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        _httpClient = httpClient;

        var baseUrl = settings.BaseUrl.Trim().TrimEnd('/');
        _endpointUrl = $"{baseUrl}/chat/completions";
        _host = new Uri(baseUrl, UriKind.Absolute).Host;
    }

    public async Task<string> CompleteAsync(
        PrescriptionImage image,
        string instructions,
        string userText,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(userText);

        using var request = BuildHttpRequest(image, instructions, userText);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(RequestTimeout);

        var responseBody = await SendRequestAsync(request, cancellationToken, timeoutCts.Token);
        return ExtractContentText(responseBody);
    }

    private HttpRequestMessage BuildHttpRequest(
        PrescriptionImage image,
        string instructions,
        string userText)
    {
        var payload = new
        {
            model = _settings.Model.Trim(),
            messages = new object[]
            {
                new { role = "system", content = instructions },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = userText },
                        new
                        {
                            type = "image_url",
                            image_url = new
                            {
                                url = $"data:{image.MediaType};base64,{image.ToBase64()}",
                            },
                        },
                    },
                },
            },
        };

        var request = new HttpRequestMessage(HttpMethod.Post, _endpointUrl)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json"),
        };

        if (_apiKey is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        return request;
    }

    private async Task<string> SendRequestAsync(
        HttpRequestMessage request,
        CancellationToken callerToken,
        CancellationToken linkedToken)
    {
        try
        {
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                linkedToken);
            if (!response.IsSuccessStatusCode)
            {
                var code = (int)response.StatusCode;
                var errorBody = code is 400 or 422
                    ? await ReadBoundedContentAsync(
                        response.Content,
                        MaxErrorBodyBytes,
                        linkedToken,
                        throwIfExceeded: false)
                    : string.Empty;
                throw CreateHttpStatusException(response.StatusCode, errorBody);
            }

            return await ReadBoundedContentAsync(
                response.Content,
                MaxResponseBytes,
                linkedToken,
                throwIfExceeded: true);
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            throw new RecognitionException("Превышено время ожидания", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new RecognitionException($"Нет соединения с API ({_host})", ex);
        }
    }

    private static async Task<string> ReadBoundedContentAsync(
        HttpContent content,
        int maxBytes,
        CancellationToken cancellationToken,
        bool throwIfExceeded)
    {
        if (throwIfExceeded && content.Headers.ContentLength > maxBytes)
        {
            throw new RecognitionException("Ответ модели слишком большой");
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        while (true)
        {
            var remaining = maxBytes - (int)buffer.Length;
            var toRead = throwIfExceeded
                ? Math.Min(chunk.Length, remaining + 1)
                : Math.Min(chunk.Length, remaining);
            if (toRead <= 0)
            {
                break;
            }

            var read = await stream.ReadAsync(chunk.AsMemory(0, toRead), cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > maxBytes)
            {
                throw new RecognitionException("Ответ модели слишком большой");
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        using var reader = new StreamReader(buffer, GetContentEncoding(content), detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static Encoding GetContentEncoding(HttpContent content)
    {
        var charSet = content.Headers.ContentType?.CharSet;
        if (string.IsNullOrWhiteSpace(charSet))
        {
            return Encoding.UTF8;
        }

        try
        {
            return Encoding.GetEncoding(charSet.Trim('"'));
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }

    private RecognitionException CreateHttpStatusException(HttpStatusCode statusCode, string body)
    {
        var code = (int)statusCode;
        var message = code switch
        {
            401 => "Неверный API-ключ",
            403 => "Нет доступа к модели с этим ключом",
            404 => "Модель или адрес API не найдены",
            429 => "Превышен лимит запросов, попробуйте позже",
            400 or 422 => FormatBadRequestMessage(body),
            >= 500 => "Сервис временно недоступен",
            _ => $"Ошибка API (HTTP {code})",
        };

        return new RecognitionException(message);
    }

    private string FormatBadRequestMessage(string body)
    {
        var errorMessage = TryExtractErrorMessage(body);
        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            return "Запрос отклонён";
        }

        var sanitized = _apiKey is null
            ? errorMessage
            : errorMessage.Replace(_apiKey, "***", StringComparison.Ordinal);
        sanitized = JsonResponseExtractor.TruncateSafely(sanitized.Trim(), MaxErrorMessageLength);

        return $"Запрос отклонён: {sanitized}";
    }

    private static string? TryExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("error", out var errorElement)
                && errorElement.ValueKind == JsonValueKind.Object
                && errorElement.TryGetProperty("message", out var messageElement)
                && messageElement.ValueKind == JsonValueKind.String)
            {
                return messageElement.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static string ExtractContentText(string responseBody)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("choices", out var choices)
                || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0)
            {
                throw new RecognitionException(RecognitionResponseParser.UnexpectedFormatMessage);
            }

            var firstChoice = choices[0];
            ThrowOnRefusalOrTruncation(firstChoice);
            if (firstChoice.ValueKind != JsonValueKind.Object
                || !firstChoice.TryGetProperty("message", out var message)
                || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("content", out var content))
            {
                throw new RecognitionException(RecognitionResponseParser.UnexpectedFormatMessage);
            }

            return ReadContentElement(content);
        }
        catch (JsonException ex)
        {
            throw new RecognitionException(RecognitionResponseParser.UnexpectedFormatMessage, ex);
        }
    }

    private static void ThrowOnRefusalOrTruncation(JsonElement choice)
    {
        if (choice.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        string? finishReason = choice.TryGetProperty("finish_reason", out var reason)
            && reason.ValueKind == JsonValueKind.String ? reason.GetString() : null;
        bool hasRefusal = choice.TryGetProperty("message", out var message)
            && message.ValueKind == JsonValueKind.Object
            && message.TryGetProperty("refusal", out var refusal)
            && refusal.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(refusal.GetString());

        if (hasRefusal || finishReason == "content_filter")
        {
            throw new RecognitionException("Модель отказалась обрабатывать изображение. Попробуйте другое фото.");
        }

        if (finishReason == "length")
        {
            throw new RecognitionException("Ответ модели обрезан: на фото слишком много текста. Сфотографируйте часть бланка.");
        }
    }

    private static string ReadContentElement(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.String)
        {
            return content.GetString() ?? string.Empty;
        }

        if (content.ValueKind != JsonValueKind.Array)
        {
            throw new RecognitionException(RecognitionResponseParser.UnexpectedFormatMessage);
        }

        var builder = new StringBuilder();
        foreach (var part in content.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.Object
                && part.TryGetProperty("type", out var typeElement)
                && typeElement.ValueKind == JsonValueKind.String
                && string.Equals(typeElement.GetString(), "text", StringComparison.OrdinalIgnoreCase)
                && part.TryGetProperty("text", out var textElement)
                && textElement.ValueKind == JsonValueKind.String)
            {
                builder.Append(textElement.GetString());
            }
        }

        return builder.ToString();
    }
}
