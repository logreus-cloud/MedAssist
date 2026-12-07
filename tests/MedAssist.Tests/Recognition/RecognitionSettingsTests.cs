using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class RecognitionSettingsTests
{
    [Fact]
    public void Default_WithApiKey_IsValid()
    {
        var problems = RecognitionSettings.Default.Validate("sk-ant-test");

        Assert.Empty(problems);
    }

    [Fact]
    public void Anthropic_WithoutApiKey_ReturnsProblem()
    {
        var problems = RecognitionSettings.Default.Validate("   ");

        Assert.Contains("Укажите API-ключ", problems);
    }

    [Fact]
    public void OpenAiCompatible_WithoutApiKey_IsValid()
    {
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "llava",
            "http://localhost:11434/v1");

        var problems = settings.Validate(null);

        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("http://localhost:11434/v1")]
    [InlineData("http://127.0.0.1:1234/v1")]
    [InlineData("http://10.0.2.2:11434/v1")]
    [InlineData("http://192.168.1.50:11434/v1")]
    [InlineData("http://10.10.0.5:8080/v1")]
    [InlineData("http://172.16.0.1:8080/v1")]
    [InlineData("http://172.31.255.254:8080/v1")]
    public void Http_LocalOrPrivateAddress_IsAllowed(string baseUrl)
    {
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "vision-model",
            baseUrl);

        var problems = settings.Validate(null);

        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("http://example.com/v1")]
    [InlineData("http://172.32.0.1/v1")]
    public void Http_ExternalAddress_RequiresHttps(string baseUrl)
    {
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            baseUrl);

        var problems = settings.Validate("key");

        Assert.Contains("Для внешних адресов нужен https", problems);
    }

    [Fact]
    public void EmptyModel_ReturnsProblem()
    {
        var settings = RecognitionSettings.Default with { Model = "  " };

        var problems = settings.Validate("sk-ant-test");

        Assert.Contains("Укажите модель", problems);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://api.example.com/v1")]
    [InlineData("https://example.com/v1?ver=1")]
    [InlineData("https://example.com/v1#docs")]
    [InlineData("https://user:pass@example.com/v1")]
    [InlineData("https://user@example.com/v1")]
    public void InvalidBaseUrl_ReturnsProblem(string baseUrl)
    {
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            baseUrl);

        var problems = settings.Validate(null);

        Assert.Contains("Некорректный адрес API", problems);
    }

    [Theory]
    [InlineData("sk-test\n123")]
    [InlineData("sk-test\r\n123")]
    [InlineData("sk-test 123")]
    [InlineData("ключ123")]
    [InlineData("sk-\u200Btest")]
    public void ApiKey_WithInvalidCharacters_ReturnsProblemWithoutLeakingKey(string apiKey)
    {
        var problems = RecognitionSettings.Default.Validate(apiKey);

        Assert.Contains("Некорректный формат API-ключа", problems);
        Assert.All(problems, problem => Assert.DoesNotContain(apiKey, problem));
    }
}
