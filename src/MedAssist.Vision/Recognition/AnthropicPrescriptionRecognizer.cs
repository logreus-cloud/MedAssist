namespace MedAssist.Vision.Recognition;

public sealed class AnthropicPrescriptionRecognizer : IPrescriptionRecognizer
{
    private readonly AnthropicVisionClient _client;

    public AnthropicPrescriptionRecognizer(
        RecognitionSettings settings,
        string apiKey,
        HttpClient? httpClient = null)
    {
        _client = new AnthropicVisionClient(settings, apiKey, httpClient);
    }

    public async Task<RecognitionResult> RecognizeAsync(
        PrescriptionImage image,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);

        var (text, wasTruncated) = await _client.CompleteRawAsync(
            image,
            RecognitionPrompt.Instructions,
            RecognitionPrompt.UserText,
            cancellationToken);
        try
        {
            return RecognitionResponseParser.Parse(text);
        }
        catch (RecognitionException ex) when (wasTruncated)
        {
            throw new RecognitionException("Ответ модели обрезан", ex);
        }
    }
}
