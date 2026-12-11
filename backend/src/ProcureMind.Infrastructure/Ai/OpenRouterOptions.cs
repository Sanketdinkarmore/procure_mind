namespace ProcureMind.Infrastructure.Ai;

public class OpenRouterOptions
{
    public const string SectionName = "AI:OpenRouter";

    public string? ApiKey { get; set; }

    /// <summary>Default is a free NVIDIA Nemotron model on OpenRouter.</summary>
    public string Model { get; set; } = "nvidia/nemotron-nano-9b-v2:free";

    /// <summary>
    /// Vision model used for scanned-image OCR when Gemini fails. Text-only models
    /// are rejected by OpenRouter for image input, so this stays separate from <see cref="Model"/>.
    /// </summary>
    public string OcrModel { get; set; } = "nvidia/nemotron-3.5-super-vl:free";

    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";

    public int TimeoutSeconds { get; set; } = 90;

    public int MaxInputCharacters { get; set; } = 20000;

    public string? SiteUrl { get; set; }

    public string AppName { get; set; } = "ProcureMind AI";
}
