using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Vision.Recognition;

namespace MedAssist.App.ViewModels;

/// <summary>Кнопка пресета модели или адреса API.</summary>
public sealed class PresetOption
{
    public PresetOption(Preset preset, Action<string> onSelect)
    {
        ArgumentNullException.ThrowIfNull(preset);
        ArgumentNullException.ThrowIfNull(onSelect);
        Title = preset.Title;
        Value = preset.Value;
        SelectCommand = new RelayCommand(() => onSelect(Value));
    }

    public string Title { get; }

    public string Value { get; }

    public IRelayCommand SelectCommand { get; }
}

/// <summary>Модель представления экрана настроек распознавания рецепта.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly IReadOnlyList<string> ProviderNames =
    [
        "Anthropic (Claude)",
        "OpenAI-совместимый API (OpenAI, OpenRouter, Ollama, LM Studio, свой)"
    ];

    private static readonly IReadOnlyList<PresetOption> EmptyPresets = [];

    private readonly IRecognitionSettingsStore _store;
    private readonly IReadOnlyList<PresetOption> _anthropicModelPresets;
    private readonly IReadOnlyList<PresetOption> _anthropicBaseUrlPresets;
    private readonly IReadOnlyList<PresetOption> _openAiBaseUrlPresets;
    private bool _isLoading;
    private int _keyLoadVersion;

    public SettingsViewModel(IRecognitionSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _anthropicModelPresets = ModelPresets.AnthropicModels
            .Select(preset => new PresetOption(preset, SelectModelPreset))
            .ToArray();
        _anthropicBaseUrlPresets = ModelPresets.AnthropicBaseUrls
            .Select(preset => new PresetOption(preset, SelectBaseUrlPreset))
            .ToArray();
        _openAiBaseUrlPresets = ModelPresets.OpenAiBaseUrls
            .Select(preset => new PresetOption(preset, SelectBaseUrlPreset))
            .ToArray();

        _isLoading = true;
        try
        {
            SelectedProviderIndex = 0;
            Model = string.Empty;
            BaseUrl = string.Empty;
            ApiKey = string.Empty;
            StatusMessage = string.Empty;
            IsDirty = false;
        }
        finally
        {
            _isLoading = false;
        }
    }

    public IReadOnlyList<string> ProviderOptions => ProviderNames;

    public ObservableCollection<string> ValidationErrors { get; } = [];

    public bool HasValidationErrors => ValidationErrors.Count > 0;

    [ObservableProperty]
    public partial int SelectedProviderIndex { get; set; }

    [ObservableProperty]
    public partial string Model { get; set; }

    [ObservableProperty]
    public partial string BaseUrl { get; set; }

    [ObservableProperty]
    public partial string ApiKey { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsApiKeyHidden))]
    public partial bool IsApiKeyVisible { get; set; }

    public bool IsApiKeyHidden => !IsApiKeyVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatusMessage))]
    public partial string StatusMessage { get; set; }

    [ObservableProperty]
    public partial bool IsDirty { get; set; }

    public bool HasStatusMessage => !string.IsNullOrEmpty(StatusMessage);

    public IReadOnlyList<PresetOption> ModelPresetOptions => SelectedProvider == RecognitionProvider.Anthropic
        ? _anthropicModelPresets
        : EmptyPresets;

    public bool HasModelPresets => ModelPresetOptions.Count > 0;

    public bool ShowOpenAiModelHint => SelectedProvider == RecognitionProvider.OpenAiCompatible;

    public IReadOnlyList<PresetOption> BaseUrlPresetOptions => SelectedProvider == RecognitionProvider.Anthropic
        ? _anthropicBaseUrlPresets
        : _openAiBaseUrlPresets;

    public string ApiKeyPlaceholder => SelectedProvider == RecognitionProvider.Anthropic
        ? "sk-ant-…"
        : "Необязательно для локальных серверов";

    private RecognitionProvider SelectedProvider => SelectedProviderIndex == 1
        ? RecognitionProvider.OpenAiCompatible
        : RecognitionProvider.Anthropic;

    [RelayCommand]
    private async Task LoadAsync()
    {
        int version = ++_keyLoadVersion;
        _isLoading = true;
        RecognitionSettings settings;
        try
        {
            settings = _store.Load();
            SelectedProviderIndex = ToProviderIndex(settings.Provider);
            Model = settings.Model;
            BaseUrl = settings.BaseUrl;
            IsDirty = false;
            ClearMessages();
            NotifyProviderDependentProperties();
        }
        finally
        {
            _isLoading = false;
        }

        await ApplyLoadedApiKeyAsync(settings.Provider, version);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ClearMessages();

        var settings = new RecognitionSettings(
            SelectedProvider,
            (Model ?? string.Empty).Trim(),
            (BaseUrl ?? string.Empty).Trim());

        string trimmedKey = (ApiKey ?? string.Empty).Trim();
        IReadOnlyList<string> problems = settings.Validate(trimmedKey);
        if (problems.Count > 0)
        {
            SetValidationErrors(problems);
            return;
        }

        try
        {
            await _store.SaveApiKeyAsync(settings.Provider, trimmedKey);
            _store.Save(settings);
            _isLoading = true;
            try
            {
                Model = settings.Model;
                BaseUrl = settings.BaseUrl;
                ApiKey = trimmedKey;
                IsDirty = false;
                StatusMessage = "Сохранено";
            }
            finally
            {
                _isLoading = false;
            }
        }
        catch (InvalidOperationException ex)
        {
            SetValidationErrors([ex.Message]);
        }
    }

    [RelayCommand]
    private void ToggleApiKeyVisibility() => IsApiKeyVisible = !IsApiKeyVisible;

    partial void OnSelectedProviderIndexChanged(int value)
    {
        if (value is not (0 or 1))
            return;

        NotifyProviderDependentProperties();
        if (_isLoading)
            return;

        IsDirty = true;
        RecognitionProvider provider = SelectedProvider;
        RecognitionSettings defaults = ModelPresets.DefaultFor(provider);
        Model = defaults.Model;
        BaseUrl = defaults.BaseUrl;
        ClearMessages();

        int version = ++_keyLoadVersion;
        _ = ApplyLoadedApiKeyAsync(provider, version);
    }

    partial void OnModelChanged(string value) => MarkDirtyIfInteractive();

    partial void OnBaseUrlChanged(string value) => MarkDirtyIfInteractive();

    partial void OnApiKeyChanged(string value)
    {
        if (_isLoading)
            return;

        ++_keyLoadVersion;
        MarkDirtyIfInteractive();
    }

    private async Task ApplyLoadedApiKeyAsync(RecognitionProvider provider, int version)
    {
        string? key = await _store.GetApiKeyAsync(provider);
        if (version != _keyLoadVersion || SelectedProvider != provider)
            return;

        _isLoading = true;
        try
        {
            ApiKey = key ?? string.Empty;
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SelectModelPreset(string value)
    {
        Model = value;
        StatusMessage = string.Empty;
    }

    private void SelectBaseUrlPreset(string value)
    {
        BaseUrl = value;
        StatusMessage = string.Empty;
    }

    private void MarkDirtyIfInteractive()
    {
        if (_isLoading)
            return;

        IsDirty = true;
        StatusMessage = string.Empty;
    }

    private void ClearMessages()
    {
        if (ValidationErrors.Count > 0)
        {
            ValidationErrors.Clear();
            OnPropertyChanged(nameof(HasValidationErrors));
        }

        StatusMessage = string.Empty;
    }

    private void SetValidationErrors(IEnumerable<string> errors)
    {
        ValidationErrors.Clear();
        foreach (string error in errors)
            ValidationErrors.Add(error);

        OnPropertyChanged(nameof(HasValidationErrors));
    }

    private void NotifyProviderDependentProperties()
    {
        OnPropertyChanged(nameof(ModelPresetOptions));
        OnPropertyChanged(nameof(HasModelPresets));
        OnPropertyChanged(nameof(ShowOpenAiModelHint));
        OnPropertyChanged(nameof(BaseUrlPresetOptions));
        OnPropertyChanged(nameof(ApiKeyPlaceholder));
    }

    private static int ToProviderIndex(RecognitionProvider provider) => provider switch
    {
        RecognitionProvider.OpenAiCompatible => 1,
        _ => 0
    };
}
