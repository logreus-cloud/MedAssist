using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class RecognizerFactoryTests
{
    [Fact]
    public void Create_AnthropicProvider_ReturnsAnthropicRecognizer()
    {
        using var httpClient = new HttpClient();

        var recognizer = RecognizerFactory.Create(
            RecognitionSettings.Default,
            "sk-ant-test-key",
            httpClient);

        Assert.IsType<AnthropicPrescriptionRecognizer>(recognizer);
    }

    [Fact]
    public void Create_OpenAiCompatibleProvider_ReturnsOpenAiCompatibleRecognizer()
    {
        using var httpClient = new HttpClient();
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "llava",
            "http://localhost:11434/v1");

        var recognizer = RecognizerFactory.Create(settings, null, httpClient);

        Assert.IsType<OpenAiCompatiblePrescriptionRecognizer>(recognizer);
    }

    [Fact]
    public void AnthropicRecognizer_MismatchedProvider_ThrowsRecognitionException()
    {
        using var httpClient = new HttpClient();
        var settings = new RecognitionSettings(
            RecognitionProvider.OpenAiCompatible,
            "gpt-4o",
            "https://api.openai.com/v1");

        Assert.Throws<RecognitionException>(
            () => new AnthropicPrescriptionRecognizer(settings, null!, httpClient));
    }

    [Theory]
    [InlineData("sk-ant-secret\n456", "sk-ant-secret")]
    [InlineData("ключ-секрет", "секрет")]
    public void AnthropicRecognizer_InvalidApiKeyCharacters_ThrowsWithoutLeakingKey(
        string badKey,
        string secretFragment)
    {
        using var httpClient = new HttpClient();

        var ex = Assert.Throws<RecognitionException>(
            () => new AnthropicPrescriptionRecognizer(RecognitionSettings.Default, badKey, httpClient));

        Assert.Contains("Некорректный формат API-ключа", ex.Message);
        Assert.DoesNotContain(badKey, ex.Message);
        Assert.DoesNotContain(secretFragment, ex.Message);
    }
}
