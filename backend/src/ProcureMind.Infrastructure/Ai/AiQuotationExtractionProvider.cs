using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// The single AI provider chain — Groq first, then OpenRouter, then Gemini — used by
/// both quotation and invoice extraction. It moves to the next configured provider
/// only when the previous one fails, and configuration problems fail softly.
/// </summary>
public class AiQuotationExtractionProvider : IQuotationExtractionProvider, IAiJsonExtractor
{
    private readonly AiOptions _aiOptions;
    private readonly OpenRouterOptions _openRouterOptions;
    private readonly GeminiOptions _geminiOptions;
    private readonly GroqOptions _groqOptions;
    private readonly OpenRouterQuotationExtractionProvider _openRouter;
    private readonly GeminiQuotationExtractionProvider _gemini;
    private readonly GroqQuotationExtractionProvider _groq;
    private readonly ILogger<AiQuotationExtractionProvider> _logger;

    public AiQuotationExtractionProvider(
        IOptions<AiOptions> aiOptions,
        IOptions<OpenRouterOptions> openRouterOptions,
        IOptions<GeminiOptions> geminiOptions,
        IOptions<GroqOptions> groqOptions,
        OpenRouterQuotationExtractionProvider openRouter,
        GeminiQuotationExtractionProvider gemini,
        GroqQuotationExtractionProvider groq,
        ILogger<AiQuotationExtractionProvider> logger)
    {
        _aiOptions = aiOptions.Value;
        _openRouterOptions = openRouterOptions.Value;
        _geminiOptions = geminiOptions.Value;
        _groqOptions = groqOptions.Value;
        _openRouter = openRouter;
        _gemini = gemini;
        _groq = groq;
        _logger = logger;
    }

    public Task<AiExtractionResult> ExtractQuotationAsync(
        string documentName,
        string documentText,
        CancellationToken cancellationToken = default) =>
        RunAsync(
            new AiJsonExtractionRequest(
                QuotationExtractionPrompt.System,
                QuotationExtractionPrompt.BuildUserPrompt(documentName, documentText)),
            cancellationToken);

    public Task<AiExtractionResult> ExtractAsync(
        AiJsonExtractionRequest request,
        CancellationToken cancellationToken = default) =>
        RunAsync(request, cancellationToken);

    private async Task<AiExtractionResult> RunAsync(
        AiJsonExtractionRequest request,
        CancellationToken cancellationToken)
    {
        var order = AiProviderSelection.Order(
            _aiOptions.PrimaryProvider,
            !string.IsNullOrWhiteSpace(_geminiOptions.ApiKey),
            !string.IsNullOrWhiteSpace(_groqOptions.ApiKey),
            !string.IsNullOrWhiteSpace(_openRouterOptions.ApiKey));

        if (order.Count == 0)
        {
            throw new AppException(
                "AI extraction is not configured. Set AI:Gemini:ApiKey, AI:Groq:ApiKey or "
                + "AI:OpenRouter:ApiKey (environment variables AI__Gemini__ApiKey, "
                + "AI__Groq__ApiKey, AI__OpenRouter__ApiKey) to enable it.",
                503);
        }

        AppException? lastError = null;

        for (var index = 0; index < order.Count; index++)
        {
            var provider = order[index];

            try
            {
                return provider switch
                {
                    AiExtractionProviderKind.Gemini =>
                        await _gemini.ExtractJsonAsync(request, cancellationToken),
                    AiExtractionProviderKind.Groq =>
                        await _groq.ExtractJsonAsync(request, cancellationToken),
                    _ => await _openRouter.ExtractJsonAsync(request, cancellationToken)
                };
            }
            catch (AppException exception) when (index < order.Count - 1)
            {
                lastError = exception;
                _logger.LogWarning(
                    exception,
                    "{Provider} extraction failed; trying the next configured provider.",
                    provider);
            }
        }

        throw lastError ?? new AppException("No AI provider could process the document.", 502);
    }
}
