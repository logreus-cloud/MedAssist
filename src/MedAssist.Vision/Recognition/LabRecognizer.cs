namespace MedAssist.Vision.Recognition;

public sealed class LabRecognizer : ILabRecognizer
{
    private readonly IVisionModelClient _client;

    public LabRecognizer(IVisionModelClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public async Task<LabRecognitionResult> RecognizeAsync(
        PrescriptionImage image,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);

        if (_client is AnthropicVisionClient anthropicClient)
        {
            var (text, wasTruncated) = await anthropicClient.CompleteRawAsync(
                image,
                LabRecognitionPrompt.Instructions,
                LabRecognitionPrompt.UserText,
                cancellationToken);
            try
            {
                return LabRecognitionResponseParser.Parse(text);
            }
            catch (RecognitionException ex) when (wasTruncated)
            {
                throw new RecognitionException("Ответ модели обрезан", ex);
            }
        }

        var raw = await _client.CompleteAsync(
            image,
            LabRecognitionPrompt.Instructions,
            LabRecognitionPrompt.UserText,
            cancellationToken);
        return LabRecognitionResponseParser.Parse(raw);
    }
}
