using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// Uses the configured provider chain for quotation comparison: Gemini, then Groq,
/// then OpenRouter. Missing configuration fails softly with a clear message.
/// </summary>
public class AiQuotationComparisonAdvisor : IQuotationComparisonAdvisor
{
    private readonly AiOptions _aiOptions;
    private readonly OpenRouterOptions _openRouterOptions;
    private readonly GeminiOptions _geminiOptions;
    private readonly GroqOptions _groqOptions;
    private readonly OpenRouterQuotationComparisonAdvisor _openRouter;
    private readonly GeminiQuotationComparisonAdvisor _gemini;
    private readonly GroqQuotationComparisonAdvisor _groq;
    private readonly ILogger<AiQuotationComparisonAdvisor> _logger;

    public AiQuotationComparisonAdvisor(
        IOptions<AiOptions> aiOptions,
        IOptions<OpenRouterOptions> openRouterOptions,
        IOptions<GeminiOptions> geminiOptions,
        IOptions<GroqOptions> groqOptions,
        OpenRouterQuotationComparisonAdvisor openRouter,
        GeminiQuotationComparisonAdvisor gemini,
        GroqQuotationComparisonAdvisor groq,
        ILogger<AiQuotationComparisonAdvisor> logger)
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

    public async Task<QuotationComparisonProviderResult> RecommendAsync(
        string factSheetJson,
        CancellationToken cancellationToken = default)
    {
        var order = AiProviderSelection.Order(
            _aiOptions.PrimaryProvider,
            !string.IsNullOrWhiteSpace(_geminiOptions.ApiKey),
            !string.IsNullOrWhiteSpace(_groqOptions.ApiKey),
            !string.IsNullOrWhiteSpace(_openRouterOptions.ApiKey));

        if (order.Count == 0)
        {
            throw new AppException(
                "AI comparison is not configured. Set AI:Gemini:ApiKey, AI:Groq:ApiKey or "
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
                        await _gemini.RecommendAsync(factSheetJson, cancellationToken),
                    AiExtractionProviderKind.Groq =>
                        await _groq.RecommendAsync(factSheetJson, cancellationToken),
                    _ => await _openRouter.RecommendAsync(factSheetJson, cancellationToken)
                };
            }
            catch (AppException exception) when (index < order.Count - 1)
            {
                lastError = exception;
                _logger.LogWarning(
                    exception,
                    "{Provider} comparison failed; trying the next configured provider.",
                    provider);
            }
        }

        throw lastError ?? new AppException("No AI provider could compare the quotations.", 502);
    }
}
