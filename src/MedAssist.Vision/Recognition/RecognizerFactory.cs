namespace MedAssist.Vision.Recognition;

public static class RecognizerFactory
{
    /// <remarks>
    /// Для OpenAI-совместимого провайдера у <paramref name="httpClient"/> следует задать
    /// <see cref="Timeout.InfiniteTimeSpan"/> или таймаут не меньше 120 секунд.
    /// </remarks>
    public static IPrescriptionRecognizer Create(
        RecognitionSettings settings,
        string? apiKey,
        HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(httpClient);

        return settings.Provider switch
        {
            RecognitionProvider.Anthropic => new AnthropicPrescriptionRecognizer(
                settings,
                apiKey ?? string.Empty,
                httpClient),
            RecognitionProvider.OpenAiCompatible => new OpenAiCompatiblePrescriptionRecognizer(
                settings,
                apiKey,
                httpClient),
            _ => throw new RecognitionException("Неизвестный провайдер распознавания"),
        };
    }

    public static ILabRecognizer CreateLabRecognizer(
        RecognitionSettings settings,
        string? apiKey,
        HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(httpClient);

        IVisionModelClient client = settings.Provider switch
        {
            RecognitionProvider.Anthropic => new AnthropicVisionClient(
                settings,
                apiKey ?? string.Empty,
                httpClient),
            RecognitionProvider.OpenAiCompatible => new OpenAiCompatibleVisionClient(
                settings,
                apiKey,
                httpClient),
            _ => throw new RecognitionException("Неизвестный провайдер распознавания"),
        };

        return new LabRecognizer(client);
    }
}
