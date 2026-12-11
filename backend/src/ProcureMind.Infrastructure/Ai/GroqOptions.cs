namespace ProcureMind.Infrastructure.Ai;

public class GroqOptions
{
    public const string SectionName = "AI:Groq";

    public string? ApiKey { get; set; }

    /// <summary>Groq text model used for extraction and comparison.</summary>
    public string Model { get; set; } = "openai/gpt-oss-20b";

    public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1";

    public int TimeoutSeconds { get; set; } = 90;

    public int MaxInputCharacters { get; set; } = 20000;
}
