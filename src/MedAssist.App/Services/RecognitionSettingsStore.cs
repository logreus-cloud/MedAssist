using MedAssist.Vision.Recognition;
using Microsoft.Maui.Storage;

namespace MedAssist.App.Services;

/// <summary>Хранит настройки распознавания в Preferences, а API-ключи в SecureStorage.</summary>
public sealed class RecognitionSettingsStore : IRecognitionSettingsStore
{
    private const string ProviderKey = "rec_provider";
    private const string ModelKey = "rec_model";
    private const string BaseUrlKey = "rec_base_url";
    private const string AnthropicApiKeyName = "api_key_anthropic";
    private const string OpenAiApiKeyName = "api_key_openai_compatible";

    public RecognitionSettings Load()
    {
        if (!Preferences.Default.ContainsKey(ProviderKey)
            || !Preferences.Default.ContainsKey(ModelKey)
            || !Preferences.Default.ContainsKey(BaseUrlKey))
        {
            return RecognitionSettings.Default;
        }

        string rawProvider = Preferences.Default.Get(ProviderKey, string.Empty);
        if (!Enum.TryParse(rawProvider, ignoreCase: false, out RecognitionProvider provider)
            || !Enum.IsDefined(provider))
        {
            return RecognitionSettings.Default;
        }

        string model = Preferences.Default.Get(ModelKey, string.Empty);
        string baseUrl = Preferences.Default.Get(BaseUrlKey, string.Empty);
        if (string.IsNullOrWhiteSpace(model)
            || string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return RecognitionSettings.Default;
        }

        return new RecognitionSettings(provider, model.Trim(), baseUrl.Trim());
    }

    public void Save(RecognitionSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Preferences.Default.Set(ProviderKey, settings.Provider.ToString());
        Preferences.Default.Set(ModelKey, settings.Model ?? string.Empty);
        Preferences.Default.Set(BaseUrlKey, settings.BaseUrl ?? string.Empty);
    }

    public async Task<string?> GetApiKeyAsync(RecognitionProvider provider)
    {
        string storageKey = GetApiKeyName(provider);
        try
        {
            string? value = await SecureStorage.Default.GetAsync(storageKey);
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public async Task SaveApiKeyAsync(RecognitionProvider provider, string? key)
    {
        string storageKey = GetApiKeyName(provider);
        try
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                SecureStorage.Default.Remove(storageKey);
                return;
            }

            await SecureStorage.Default.SetAsync(storageKey, key.Trim());
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Не удалось сохранить ключ в защищённом хранилище", ex);
        }
    }

    private static string GetApiKeyName(RecognitionProvider provider) => provider switch
    {
        RecognitionProvider.Anthropic => AnthropicApiKeyName,
        RecognitionProvider.OpenAiCompatible => OpenAiApiKeyName,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Неизвестный провайдер.")
    };
}
