namespace MedAssist.Vision.Recognition;

public interface IPrescriptionRecognizer
{
    Task<RecognitionResult> RecognizeAsync(
        PrescriptionImage image,
        CancellationToken cancellationToken = default);
}
