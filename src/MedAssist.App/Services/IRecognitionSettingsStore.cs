using MedAssist.Vision.Recognition;

namespace MedAssist.App.Services;

/// <summary>Хранилище настроек распознавания рецептов и API-ключей.</summary>
public interface IRecognitionSettingsStore
{
    RecognitionSettings Load();

    void Save(RecognitionSettings settings);

    Task<string?> GetApiKeyAsync(RecognitionProvider provider);

    Task SaveApiKeyAsync(RecognitionProvider provider, string? key);
}
