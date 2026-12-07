namespace MedAssist.Vision.Recognition;

public sealed record RecognizedLine(string Text, double? Confidence)
{
    public const double LowConfidenceThreshold = 0.6;

    public bool IsLowConfidence => Confidence is < LowConfidenceThreshold;
}

public sealed record RecognitionResult(IReadOnlyList<RecognizedLine> Lines);
