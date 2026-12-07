namespace MedAssist.Vision.Recognition;

public sealed class OpenAiCompatiblePrescriptionRecognizer : IPrescriptionRecognizer
{
    private readonly OpenAiCompatibleVisionClient _client;

    /// <remarks>
    /// Для работы полного 120-секундного таймаута у передаваемого <paramref name="httpClient"/>
    /// следует задать <see cref="Timeout.InfiniteTimeSpan"/> или значение не меньше 120 секунд.
    /// </remarks>
    public OpenAiCompatiblePrescriptionRecognizer(
        RecognitionSettings settings,
        string? apiKey,
        HttpClient httpClient)
    {
        _client = new OpenAiCompatibleVisionClient(settings, apiKey, httpClient);
    }

    public async Task<RecognitionResult> RecognizeAsync(
        PrescriptionImage image,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);

        var contentText = await _client.CompleteAsync(
            image,
            RecognitionPrompt.Instructions,
            RecognitionPrompt.UserText,
            cancellationToken);
        return RecognitionResponseParser.Parse(contentText);
    }
}
