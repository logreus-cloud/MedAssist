using MedAssist.Vision.Recognition;

namespace MedAssist.App.Services;

/// <summary>Распознанный бланк, ожидающий проверки пользователем.</summary>
/// <param name="MemberId">Член семьи, для которого распознавали: пока шло распознавание, текущий мог смениться.</param>
public sealed record LabReviewData(PrescriptionImage Image, LabRecognitionResult Result, string ModelName, Guid MemberId, string MemberName);

/// <summary>Передаёт результат распознавания со списка анализов на экран проверки.</summary>
public interface ILabReviewSession
{
    void Put(LabReviewData data);

    /// <summary>Забирает данные (повторный вызов вернёт null).</summary>
    LabReviewData? Take();
}

public sealed class LabReviewSession : ILabReviewSession
{
    private LabReviewData? _data;

    public void Put(LabReviewData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Interlocked.Exchange(ref _data, data);
    }

    public LabReviewData? Take() => Interlocked.Exchange(ref _data, null);
}
