using MedAssist.Vision.Recognition;
#if ANDROID
using Microsoft.Maui.ApplicationModel;
#endif
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace MedAssist.App.Services;

/// <summary>Получает фото рецепта через камеру или галерею устройства.</summary>
public sealed class PhotoPicker : IPhotoPicker
{
    public bool CanCapture => MediaPicker.Default.IsCaptureSupported;

    public async Task<PrescriptionImage?> CaptureAsync()
    {
#if ANDROID
        PermissionStatus status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
            throw new RecognitionException("Нет доступа к камере");
#endif

        FileResult? file = await MediaPicker.Default.CapturePhotoAsync(CreateOptions());
        return file is null ? null : await ReadImageAsync(file);
    }

    public async Task<PrescriptionImage?> PickAsync()
    {
        var files = await MediaPicker.Default.PickPhotosAsync(CreateOptions());
        FileResult? file = files?.FirstOrDefault();
        return file is null ? null : await ReadImageAsync(file);
    }

    private static MediaPickerOptions CreateOptions() => new()
    {
        MaximumWidth = 1568,
        MaximumHeight = 1568,
        CompressionQuality = 85,
        RotateImage = true
    };

    private static async Task<PrescriptionImage> ReadImageAsync(FileResult file)
    {
        await using Stream stream = await file.OpenReadAsync();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);

        byte[] bytes = buffer.ToArray();
        string mediaType = ResolveMediaType(file, bytes);
        return PrescriptionImage.Create(bytes, mediaType);
    }

    private static string ResolveMediaType(FileResult file, byte[] bytes)
    {
        string normalized = NormalizeMimeType(file.ContentType);
        if (IsSupportedImageMime(normalized))
            return normalized;

        string? fromExtension = ResolveFromExtension(file);
        if (fromExtension is not null)
            return fromExtension;

        return DetectFromSignature(bytes) ?? normalized;
    }

    private static string NormalizeMimeType(string? rawContentType)
    {
        string contentType = rawContentType ?? string.Empty;
        int semicolon = contentType.IndexOf(';');
        if (semicolon >= 0)
            contentType = contentType[..semicolon];

        contentType = contentType.Trim().ToLowerInvariant();
        return contentType switch
        {
            "image/jpg" or "image/pjpeg" => "image/jpeg",
            "image/x-png" => "image/png",
            _ => contentType
        };
    }

    private static bool IsSupportedImageMime(string mediaType) =>
        mediaType is "image/jpeg" or "image/png" or "image/gif" or "image/webp";

    private static string? ResolveFromExtension(FileResult file)
    {
        string path = string.IsNullOrWhiteSpace(file.FileName) ? file.FullPath : file.FileName;
        string extension = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
        return extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            _ => null
        };
    }

    private static string? DetectFromSignature(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";

        if (bytes.Length >= 4 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
            return "image/png";

        if (bytes.Length >= 4 && bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'8')
            return "image/gif";

        if (bytes.Length >= 12
            && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
            && bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P')
            return "image/webp";

        return null;
    }
}
