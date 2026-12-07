using System.Diagnostics;
using System.Globalization;
using MedAssist.Core.MedBook;

namespace MedAssist.App.Services;

/// <summary>Файлы вложений медкнижки: хранятся только в папке данных приложения.</summary>
public static class AttachmentFiles
{
    public const long MaxSizeBytes = 20L * 1024 * 1024;

    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static FilePickerFileType PickerTypes { get; } = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.Android] = ["image/*", "application/pdf"],
        [DevicePlatform.WinUI] = [".jpg", ".jpeg", ".png", ".webp", ".pdf"],
    });

    public static string Folder => Path.Combine(FileSystem.AppDataDirectory, "attachments");

    public static string SizeText(long bytes) => bytes >= 1024 * 1024
        ? $"{(bytes / 1024d / 1024d).ToString("0.#", Ru)} МБ"
        : $"{Math.Max(1, bytes / 1024)} КБ";

    public static string MediaTypeFor(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".pdf" => "application/pdf",
        _ => "application/octet-stream",
    };

    /// <summary>Копирует выбранный файл в папку вложений. Бросает InvalidOperationException, если файл слишком большой.</summary>
    public static async Task<Attachment> CopyAsync(FileResult file, Guid eventId)
    {
        ArgumentNullException.ThrowIfNull(file);
        Directory.CreateDirectory(Folder);
        string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        string target = Path.Combine(Folder, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var source = await file.OpenReadAsync();
            if (source.CanSeek && source.Length > MaxSizeBytes)
                throw new InvalidOperationException("Файл больше 20 МБ");

            await using var destination = File.Create(target);
            await CopyLimitedAsync(source, destination);
        }
        catch
        {
            TryDelete(target);
            throw;
        }

        long size = new FileInfo(target).Length;
        return new Attachment(Guid.NewGuid(), eventId, Path.GetFileName(file.FileName), MediaTypeFor(file.FileName), target, size);
    }

    private static async Task CopyLimitedAsync(Stream source, Stream destination)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            total += read;
            if (total > MaxSizeBytes)
                throw new InvalidOperationException("Файл больше 20 МБ");

            await destination.WriteAsync(buffer.AsMemory(0, read));
        }
    }

    /// <summary>Удаляет файл, если он лежит в папке вложений. Ошибки не пробрасывает.</summary>
    public static void TryDelete(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            string full = Path.GetFullPath(path);
            string folder = Path.GetFullPath(Folder) + Path.DirectorySeparatorChar;
            if (full.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                File.Delete(full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Не удалось удалить файл вложения: {ex.Message}");
        }
    }

    /// <summary>
    /// Пути файлов вложений событий. Собрать до удаления из базы, а удалять файлы после успешной транзакции:
    /// иначе при сбое базы останутся записи о вложениях без файлов.
    /// </summary>
    public static async Task<IReadOnlyList<string>> CollectPathsAsync(IAppDatabase database, IEnumerable<Guid> eventIds)
    {
        var attachments = await database.AttachmentsAsync();
        var paths = new List<string>();
        foreach (Guid eventId in eventIds)
            paths.AddRange((await attachments.GetForEventAsync(eventId)).Select(static a => a.StoredPath));
        return paths;
    }

    public static void TryDeleteAll(IEnumerable<string> paths)
    {
        foreach (string path in paths)
            TryDelete(path);
    }
}
