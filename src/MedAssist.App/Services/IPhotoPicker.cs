using MedAssist.Vision.Recognition;

namespace MedAssist.App.Services;

/// <summary>Сервис съёмки и выбора фото рецепта.</summary>
public interface IPhotoPicker
{
    bool CanCapture { get; }

    Task<PrescriptionImage?> CaptureAsync();

    Task<PrescriptionImage?> PickAsync();
}
