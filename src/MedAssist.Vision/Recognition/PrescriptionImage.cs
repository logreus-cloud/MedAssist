namespace MedAssist.Vision.Recognition;

public sealed record PrescriptionImage(byte[] Bytes, string MediaType)
{
    public const int MaxSizeBytes = 5 * 1024 * 1024;

    private static readonly HashSet<string> SupportedMediaTypes = new(StringComparer.Ordinal)
    {
        "image/jpeg",
        "image/png",
        "image/gif",
        "image/webp",
    };

    public static PrescriptionImage Create(byte[] bytes, string mediaType)
    {
        if (bytes is null || bytes.Length == 0)
        {
            throw new RecognitionException("Пустой файл");
        }

        if (bytes.Length > MaxSizeBytes)
        {
            throw new RecognitionException("Файл слишком большой: максимум 5 МБ");
        }

        var normalized = mediaType?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || !SupportedMediaTypes.Contains(normalized))
        {
            throw new RecognitionException("Неподдерживаемый формат изображения");
        }

        return new PrescriptionImage(bytes.ToArray(), normalized);
    }

    public string ToBase64() => Convert.ToBase64String(Bytes);
}
