namespace ProcureMind.Infrastructure.Ai;

public class AiOptions
{
    public const string SectionName = "AI";

    /// <summary>
    /// Preferred provider: Groq, OpenRouter or Gemini. Groq is the default because it answers
    /// fastest; the remaining configured providers are tried in the documented fallback order.
    /// </summary>
    public string PrimaryProvider { get; set; } = "Groq";
}
