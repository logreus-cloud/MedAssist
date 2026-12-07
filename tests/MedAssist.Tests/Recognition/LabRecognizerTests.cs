using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class LabRecognizerTests
{
    [Fact]
    public async Task RecognizeAsync_UsesLabPromptAndParsesModelResponse()
    {
        var fakeClient = new FakeVisionModelClient(
            "{\"date\":\"2026-04-01\",\"items\":[{\"name\":\"ТТГ\",\"value\":2.1,\"unit\":\"мМЕ/л\",\"confidence\":0.92}]}");
        var recognizer = new LabRecognizer(fakeClient);
        var image = PrescriptionImage.Create([1, 2, 3, 4], "image/jpeg");

        var result = await recognizer.RecognizeAsync(image);

        Assert.Equal(LabRecognitionPrompt.Instructions, fakeClient.LastInstructions);
        Assert.Equal(LabRecognitionPrompt.UserText, fakeClient.LastUserText);
        Assert.Equal(new DateOnly(2026, 4, 1), result.Date);
        Assert.Single(result.Items);
        Assert.Equal("ТТГ", result.Items[0].Name);
        Assert.Equal(2.1m, result.Items[0].Value);
    }

    private sealed class FakeVisionModelClient(string response) : IVisionModelClient
    {
        public string? LastInstructions { get; private set; }

        public string? LastUserText { get; private set; }

        public Task<string> CompleteAsync(
            PrescriptionImage image,
            string instructions,
            string userText,
            CancellationToken cancellationToken = default)
        {
            LastInstructions = instructions;
            LastUserText = userText;
            return Task.FromResult(response);
        }
    }
}
