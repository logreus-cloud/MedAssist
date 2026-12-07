using System.Net;
using System.Text;
using System.Text.Json;
using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class OpenAiCompatiblePrescriptionRecognizerTests
{
    [Fact]
    public async Task RecognizeAsync_WithApiKey_SendsExpectedRequestAndParsesStringContent()
    {
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":"{\"lines\":[{\"text\":\"Нурофен 1 таб. 2 р/д 3 дней\",\"confidence\":0.9}]}"}}]}""");
        using var httpClient = new HttpClient(handler);
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            "https://api.openai.com/v1/");
        var recognizer = new OpenAiCompatiblePrescriptionRecognizer(settings, "secret-token-123", httpClient);
        var image = PrescriptionImage.Create([10, 20, 30], "image/png");

        var result = await recognizer.RecognizeAsync(image);

        Assert.Equal(HttpMethod.Post, handler.LastMethod);
        Assert.Equal("https://api.openai.com/v1/chat/completions", handler.LastUri?.ToString());
        Assert.Equal("Bearer", handler.LastAuthorizationScheme);
        Assert.Equal("secret-token-123", handler.LastAuthorizationParameter);
        Assert.Null(httpClient.DefaultRequestHeaders.Authorization);

        Assert.NotNull(handler.LastRequestBody);
        using var doc = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("gpt-4o", doc.RootElement.GetProperty("model").GetString());
        var userContent = doc.RootElement.GetProperty("messages")[1].GetProperty("content");
        var imageUrl = userContent[1].GetProperty("image_url").GetProperty("url").GetString();
        Assert.Equal($"data:image/png;base64,{image.ToBase64()}", imageUrl);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Нурофен 1 таб. 2 р/д 3 дней", line.Text);
        Assert.Equal(0.9, line.Confidence);
    }

    [Fact]
    public async Task RecognizeAsync_WithoutApiKey_OmitsAuthorizationAndParsesArrayContent()
    {
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"content":[{"type":"text","text":"{\"lines\":[{\"text\":\"Витамин D 2 кап. 1 р/д 30 дней\","},{"type":"text","text":"\"confidence\":0.85}]}"}]}}]}""");
        using var httpClient = new HttpClient(handler);
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "llava",
            "http://localhost:11434/v1");
        var recognizer = new OpenAiCompatiblePrescriptionRecognizer(settings, null, httpClient);
        var image = PrescriptionImage.Create([1, 2, 3], "image/jpeg");

        var result = await recognizer.RecognizeAsync(image);

        Assert.Null(handler.LastAuthorizationScheme);
        Assert.Null(handler.LastAuthorizationParameter);
        var line = Assert.Single(result.Lines);
        Assert.Equal("Витамин D 2 кап. 1 р/д 30 дней", line.Text);
        Assert.Equal(0.85, line.Confidence);
    }

    [Fact]
    public async Task RecognizeAsync_Unauthorized_ThrowsWithoutLeakingKey()
    {
        const string secretKey = "sk-super-secret-key-999";
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.Unauthorized,
            $"{{\"error\":{{\"message\":\"Invalid key {secretKey}\"}}}}");
        using var httpClient = new HttpClient(handler);
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            "https://api.openai.com/v1");
        var recognizer = new OpenAiCompatiblePrescriptionRecognizer(settings, secretKey, httpClient);
        var image = PrescriptionImage.Create([1, 2, 3], "image/jpeg");

        var ex = await Assert.ThrowsAsync<RecognitionException>(() => recognizer.RecognizeAsync(image));

        Assert.Equal("Неверный API-ключ", ex.Message);
        Assert.DoesNotContain(secretKey, ex.Message);
    }

    [Fact]
    public async Task RecognizeAsync_ServerError_ThrowsServiceUnavailable()
    {
        var handler = new FakeHttpMessageHandler(
            HttpStatusCode.InternalServerError,
            """{"error":{"message":"Internal error"}}""");
        using var httpClient = new HttpClient(handler);
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            "https://api.openai.com/v1");
        var recognizer = new OpenAiCompatiblePrescriptionRecognizer(settings, "key", httpClient);
        var image = PrescriptionImage.Create([1, 2, 3], "image/jpeg");

        var ex = await Assert.ThrowsAsync<RecognitionException>(() => recognizer.RecognizeAsync(image));

        Assert.Contains("временно недоступен", ex.Message);
    }

    [Theory]
    [InlineData("sk-secret\n123", "sk-secret")]
    [InlineData("ключ-секрет-123", "секрет")]
    public void Constructor_InvalidApiKeyCharacters_ThrowsWithoutLeakingKey(string badKey, string secretFragment)
    {
        using var httpClient = new HttpClient();
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            "https://api.openai.com/v1");

        var ex = Assert.Throws<RecognitionException>(
            () => new OpenAiCompatiblePrescriptionRecognizer(settings, badKey, httpClient));

        Assert.Contains("Некорректный формат API-ключа", ex.Message);
        Assert.DoesNotContain(badKey, ex.Message);
        Assert.DoesNotContain(secretFragment, ex.Message);
    }

    [Fact]
    public void Constructor_MismatchedProvider_ThrowsRecognitionException()
    {
        using var httpClient = new HttpClient();

        Assert.Throws<RecognitionException>(
            () => new OpenAiCompatiblePrescriptionRecognizer(RecognitionSettings.Default, "sk-test", httpClient));
    }

    [Fact]
    public async Task RecognizeAsync_ResponseExceedsSizeLimit_ThrowsRecognitionException()
    {
        var oversizedBody = new string('a', 2 * 1024 * 1024 + 64);
        var handler = new FakeHttpMessageHandler(HttpStatusCode.OK, oversizedBody);
        using var httpClient = new HttpClient(handler);
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            "https://api.openai.com/v1");
        var recognizer = new OpenAiCompatiblePrescriptionRecognizer(settings, "key", httpClient);
        var image = PrescriptionImage.Create([1, 2, 3], "image/jpeg");

        var ex = await Assert.ThrowsAsync<RecognitionException>(() => recognizer.RecognizeAsync(image));

        Assert.Contains("слишком большой", ex.Message);
    }

    private sealed class FakeHttpMessageHandler(HttpStatusCode statusCode, string responseBody)
        : HttpMessageHandler
    {
        public HttpMethod? LastMethod { get; private set; }
        public Uri? LastUri { get; private set; }
        public string? LastAuthorizationScheme { get; private set; }
        public string? LastAuthorizationParameter { get; private set; }
        public string? LastRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastMethod = request.Method;
            LastUri = request.RequestUri;
            LastAuthorizationScheme = request.Headers.Authorization?.Scheme;
            LastAuthorizationParameter = request.Headers.Authorization?.Parameter;
            LastRequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
            };
        }
    }
}
