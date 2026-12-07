namespace MedAssist.Vision.Recognition;

public interface ILabRecognizer
{
    Task<LabRecognitionResult> RecognizeAsync(
        PrescriptionImage image,
        CancellationToken cancellationToken = default);
}
