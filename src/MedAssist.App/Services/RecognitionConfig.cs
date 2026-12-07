using MedAssist.Vision.Recognition;

namespace MedAssist.App.Services;

/// <summary>Загружает и проверяет настройки распознавания; при ошибке ведёт пользователя на вкладку настроек.</summary>
public static class RecognitionConfig
{
    public static async Task<(RecognitionSettings Settings, string? ApiKey)?> LoadValidatedAsync(
        IRecognitionSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        RecognitionSettings settings = store.Load();
        string? apiKey = await store.GetApiKeyAsync(settings.Provider);
        IReadOnlyList<string> problems = settings.Validate(apiKey);
        if (problems.Count == 0)
            return (settings, apiKey);

        await Dialogs.AlertAsync(
            "Настройки распознавания",
            $"Настройте распознавание: {string.Join("; ", problems)}");
        await Dialogs.GoToAsync("//settings");
        return null;
    }
}
