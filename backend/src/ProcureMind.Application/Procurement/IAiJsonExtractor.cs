namespace ProcureMind.Application.Procurement;

/// <summary>Provider-neutral structured JSON generation used by invoice extraction.</summary>
public sealed record AiJsonExtractionRequest(string SystemPrompt, string UserPrompt);

/// <summary>
/// Runs one JSON extraction through the configured provider chain
/// (Groq → OpenRouter → Gemini) and only moves on when a provider fails.
/// </summary>
public interface IAiJsonExtractor
{
    Task<AiExtractionResult> ExtractAsync(
        AiJsonExtractionRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// One LLM call with a prompt chosen by the calling feature. Quotation and invoice
/// extraction share these implementations so the provider HTTP details exist once.
/// </summary>
public interface IStructuredExtractionProvider
{
    Task<AiExtractionResult> ExtractJsonAsync(
        AiJsonExtractionRequest request,
        CancellationToken cancellationToken = default);
}
