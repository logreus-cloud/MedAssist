namespace MedAssist.Vision.Recognition;

public interface IVisionModelClient
{
    Task<string> CompleteAsync(
        PrescriptionImage image,
        string instructions,
        string userText,
        CancellationToken cancellationToken = default);
}
