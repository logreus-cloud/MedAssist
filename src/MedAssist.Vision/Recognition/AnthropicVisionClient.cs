using System.Text;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;

namespace MedAssist.Vision.Recognition;

public sealed class AnthropicVisionClient : IVisionModelClient
{
    private const string OfficialBaseUrl = "https://api.anthropic.com";
    private const string FallbackBetaFlag = "server-side-fallback-2026-07-01";
    private const int MaxTokens = 4096;
    private const int MaxErrorMessageLength = 200;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(120);

    private static readonly string[] EffortModelPrefixes =
    [
        "claude-opus-5",
        "claude-sonnet-5",
        "claude-haiku-5",
        "claude-fable-5",
    ];

    private static readonly HashSet<string> FallbackExactModels = new(StringComparer.OrdinalIgnoreCase)
    {
        "claude-opus-5-5",
        "claude-opus-5",
        "claude-sonnet-5-5",
    };

    private readonly RecognitionSettings _settings;
    private readonly string _apiKey;
    private readonly IAnthropicClient _client;

    public AnthropicVisionClient(
        RecognitionSettings settings,
        string apiKey,
        HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.Provider != RecognitionProvider.Anthropic)
        {
            throw new RecognitionException("Настройки не соответствуют провайдеру Anthropic");
        }

        var problems = settings.Validate(apiKey);
        if (problems.Count > 0)
        {
            throw new RecognitionException(string.Join("; ", problems));
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new RecognitionException("Укажите API-ключ");
        }

        _settings = settings;
        _apiKey = apiKey.Trim();
        _client = CreateClient(settings, _apiKey, httpClient);
    }

    public async Task<string> CompleteAsync(
        PrescriptionImage image,
        string instructions,
        string userText,
        CancellationToken cancellationToken = default)
    {
        var (text, _) = await CompleteRawAsync(image, instructions, userText, cancellationToken);
        return text;
    }

    internal async Task<(string Text, bool WasTruncated)> CompleteRawAsync(
        PrescriptionImage image,
        string instructions,
        string userText,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(userText);

        var parameters = BuildRequestParams(image, instructions, userText);
        var response = await SendRequestAsync(parameters, cancellationToken);
        return ExtractResponse(response);
    }

    private static IAnthropicClient CreateClient(
        RecognitionSettings settings,
        string apiKey,
        HttpClient? httpClient)
    {
        var customBaseUrl = IsOfficialBaseUrl(settings.BaseUrl)
            ? null
            : settings.BaseUrl.Trim().TrimEnd('/');

        return (customBaseUrl, httpClient) switch
        {
            (not null, not null) => new AnthropicClient
            {
                ApiKey = apiKey,
                BaseUrl = customBaseUrl,
                HttpClient = httpClient,
                MaxRetries = 2,
                Timeout = RequestTimeout,
            },
            (not null, null) => new AnthropicClient
            {
                ApiKey = apiKey,
                BaseUrl = customBaseUrl,
                MaxRetries = 2,
                Timeout = RequestTimeout,
            },
            (null, not null) => new AnthropicClient
            {
                ApiKey = apiKey,
                HttpClient = httpClient,
                MaxRetries = 2,
                Timeout = RequestTimeout,
            },
            (null, null) => new AnthropicClient
            {
                ApiKey = apiKey,
                MaxRetries = 2,
                Timeout = RequestTimeout,
            },
        };
    }

    private async Task<BetaMessage> SendRequestAsync(
        MessageCreateParams parameters,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _client.Beta.Messages.Create(parameters, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or AnthropicException or HttpRequestException)
        {
            throw MapException(ex);
        }
    }

    private RecognitionException MapException(Exception ex)
    {
        return ex switch
        {
            OperationCanceledException => new RecognitionException("Превышено время ожидания", ex),
            AnthropicUnauthorizedException => new RecognitionException("Неверный API-ключ", ex),
            AnthropicForbiddenException => new RecognitionException("Нет доступа к модели с этим ключом", ex),
            AnthropicNotFoundException => new RecognitionException("Модель или адрес API не найдены", ex),
            AnthropicRateLimitException => new RecognitionException("Превышен лимит запросов, попробуйте позже", ex),
            AnthropicBadRequestException => new RecognitionException(
                $"Запрос отклонён: {SanitizeErrorMessage(ex.Message)}", ex),
            Anthropic5xxException => new RecognitionException("Сервис временно недоступен", ex),
            AnthropicIOException or HttpRequestException => new RecognitionException("Нет соединения с API", ex),
            AnthropicApiException apiEx when (int)apiEx.StatusCode >= 500 =>
                new RecognitionException("Сервис временно недоступен", ex),
            AnthropicApiException => new RecognitionException(
                $"Запрос отклонён: {SanitizeErrorMessage(ex.Message)}", ex),
            _ => new RecognitionException("Ошибка при обращении к API", ex),
        };
    }

    private static (string Text, bool WasTruncated) ExtractResponse(BetaMessage response)
    {
        if (response.StopReason == "refusal")
        {
            throw new RecognitionException(
                "Модель отказалась обрабатывать изображение. Попробуйте другое фото.");
        }

        var textBuilder = new StringBuilder();
        foreach (var block in response.Content)
        {
            if (block.TryPickText(out BetaTextBlock? textBlock))
            {
                textBuilder.Append(textBlock.Text);
            }
        }

        return (textBuilder.ToString(), response.StopReason == "max_tokens");
    }

    private MessageCreateParams BuildRequestParams(
        PrescriptionImage image,
        string instructions,
        string userText)
    {
        var messages = BuildMessages(image, userText);
        var model = _settings.Model.Trim();

        if (ShouldUseRefusalFallback(_settings.BaseUrl, model))
        {
            return new MessageCreateParams
            {
                Model = model,
                MaxTokens = MaxTokens,
                System = instructions,
                Messages = messages,
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
                Betas = [FallbackBetaFlag],
                Fallbacks = new Default(),
            };
        }

        if (SupportsEffort(model))
        {
            return new MessageCreateParams
            {
                Model = model,
                MaxTokens = MaxTokens,
                System = instructions,
                Messages = messages,
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
            };
        }

        return new MessageCreateParams
        {
            Model = model,
            MaxTokens = MaxTokens,
            System = instructions,
            Messages = messages,
        };
    }

    private static List<BetaMessageParam> BuildMessages(PrescriptionImage image, string userText) =>
    [
        new BetaUserMessageParam
        {
            Content = new List<BetaContentBlockParam>
            {
                new BetaImageBlockParam
                {
                    Source = new BetaBase64ImageSource
                    {
                        Data = image.ToBase64(),
                        MediaType = MapMediaType(image.MediaType),
                    },
                },
                new BetaTextBlockParam { Text = userText },
            },
        },
    ];

    private static MediaType MapMediaType(string mediaType) => mediaType switch
    {
        "image/jpeg" => MediaType.ImageJpeg,
        "image/png" => MediaType.ImagePng,
        "image/gif" => MediaType.ImageGif,
        "image/webp" => MediaType.ImageWebP,
        _ => throw new RecognitionException("Неподдерживаемый формат изображения"),
    };

    private static bool IsOfficialBaseUrl(string baseUrl) =>
        string.Equals(baseUrl.Trim().TrimEnd('/'), OfficialBaseUrl, StringComparison.OrdinalIgnoreCase);

    private static bool SupportsEffort(string model) =>
        EffortModelPrefixes.Any(prefix => model.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static bool ShouldUseRefusalFallback(string baseUrl, string model) =>
        IsOfficialBaseUrl(baseUrl)
        && (FallbackExactModels.Contains(model)
            || model.StartsWith("claude-fable-5", StringComparison.OrdinalIgnoreCase));

    private string SanitizeErrorMessage(string message)
    {
        var sanitized = string.IsNullOrWhiteSpace(_apiKey)
            ? message
            : message.Replace(_apiKey, "***", StringComparison.Ordinal);
        return JsonResponseExtractor.TruncateSafely(sanitized.Trim(), MaxErrorMessageLength);
    }
}
