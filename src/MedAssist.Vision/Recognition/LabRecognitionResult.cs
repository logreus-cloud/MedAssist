namespace MedAssist.Vision.Recognition;

public sealed record RecognizedLabItem(
    string Name,
    decimal Value,
    string Unit,
    double? Confidence)
{
    public const double LowConfidenceThreshold = 0.6;

    public bool IsLowConfidence => Confidence is < LowConfidenceThreshold;
}

public sealed record LabRecognitionResult(
    DateOnly? Date,
    IReadOnlyList<RecognizedLabItem> Items);
