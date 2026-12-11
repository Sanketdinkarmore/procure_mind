namespace ProcureMind.Infrastructure.Ai;

public class GeminiOptions
{
    public const string SectionName = "AI:Gemini";

    public string? ApiKey { get; set; }

    public string Model { get; set; } = "gemini-3.5-flash";

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";

    public int TimeoutSeconds { get; set; } = 90;

    public int MaxInputCharacters { get; set; } = 20000;
}
