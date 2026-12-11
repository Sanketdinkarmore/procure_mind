using Microsoft.Extensions.Logging;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// OCR with a provider chain: Gemini first, OpenRouter vision as the fallback.
/// Groq has no image model, so it is intentionally not part of the OCR chain.
/// </summary>
public class FallbackDocumentOcr : IDocumentOcr
{
    private readonly GeminiDocumentOcr _gemini;
    private readonly OpenRouterDocumentOcr _openRouter;
    private readonly ILogger<FallbackDocumentOcr> _logger;

    public FallbackDocumentOcr(
        GeminiDocumentOcr gemini,
        OpenRouterDocumentOcr openRouter,
        ILogger<FallbackDocumentOcr> logger)
    {
        _gemini = gemini;
        _openRouter = openRouter;
        _logger = logger;
    }

    public async Task<string> ExtractTextAsync(
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await _gemini.ExtractTextAsync(content, contentType, cancellationToken);
        }
        catch (AppException exception) when (exception.StatusCode is 502 or 503)
        {
            _logger.LogWarning(
                exception,
                "Gemini OCR failed; trying the OpenRouter vision fallback.");
        }

        return await _openRouter.ExtractTextAsync(content, contentType, cancellationToken);
    }
}
