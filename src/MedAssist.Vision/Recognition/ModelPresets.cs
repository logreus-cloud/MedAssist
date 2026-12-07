namespace MedAssist.Vision.Recognition;

public sealed record Preset(string Title, string Value);

public static class ModelPresets
{
    public static IReadOnlyList<Preset> AnthropicModels { get; } =
    [
        new("Claude Opus 5.5 — точнее", "claude-opus-5-5"),
        new("Claude Sonnet 5.5 — быстрее", "claude-sonnet-5-5"),
        new("Claude Haiku 5.5 — дешевле", "claude-haiku-5-5"),
    ];

    public static IReadOnlyList<Preset> AnthropicBaseUrls { get; } =
    [
        new("Anthropic", "https://api.anthropic.com"),
    ];

    public static IReadOnlyList<Preset> OpenAiBaseUrls { get; } =
    [
        new("OpenAI", "https://api.openai.com/v1"),
        new("OpenRouter", "https://openrouter.ai/api/v1"),
        new("Ollama (локально)", "http://localhost:11434/v1"),
        new("LM Studio (локально)", "http://localhost:1234/v1"),
    ];

    public static RecognitionSettings DefaultFor(RecognitionProvider provider) => provider switch
    {
        RecognitionProvider.Anthropic => RecognitionSettings.Default,
        RecognitionProvider.OpenAiCompatible => new(
            RecognitionProvider.OpenAiCompatible,
            string.Empty,
            "https://api.openai.com/v1"),
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Неизвестный провайдер."),
    };
}
