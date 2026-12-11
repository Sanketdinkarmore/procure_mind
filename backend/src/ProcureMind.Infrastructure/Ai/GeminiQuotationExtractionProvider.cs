using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// Gemini generateContent integration for quotation extraction. The API key is
/// sent as a query parameter (as documented by Google) and never leaves the server.
/// </summary>
public class GeminiQuotationExtractionProvider : IQuotationExtractionProvider, IStructuredExtractionProvider
{
    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;
    private readonly ILogger<GeminiQuotationExtractionProvider> _logger;

    public GeminiQuotationExtractionProvider(
        HttpClient httpClient,
        IOptions<GeminiOptions> options,
        ILogger<GeminiQuotationExtractionProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }


    public Task<AiExtractionResult> ExtractQuotationAsync(
        string documentName,
        string documentText,
        CancellationToken cancellationToken = default) =>
        ExtractJsonAsync(
            new AiJsonExtractionRequest(
                QuotationExtractionPrompt.System,
                QuotationExtractionPrompt.BuildUserPrompt(documentName, documentText)),
            cancellationToken);

    public async Task<AiExtractionResult> ExtractJsonAsync(
        AiJsonExtractionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new AppException(
                "Gemini extraction is not configured. Set AI:Gemini:ApiKey (environment variable AI__Gemini__ApiKey).",
                503);
        }

        var model = string.IsNullOrWhiteSpace(_options.Model) ? new GeminiOptions().Model : _options.Model.Trim();
        var text = request.UserPrompt.Length > _options.MaxInputCharacters
            ? request.UserPrompt[.._options.MaxInputCharacters]
            : request.UserPrompt;

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = request.SystemPrompt } }
            },
            contents = new object[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text } }
                }
            },
            generationConfig = new
            {
                temperature = 0,
                maxOutputTokens = 4000,
                responseMimeType = "application/json"
            }
        };

        var url =
            $"{_options.BaseUrl.TrimEnd('/')}/models/{Uri.EscapeDataString(model)}:generateContent" +
            $"?key={Uri.EscapeDataString(_options.ApiKey.Trim())}";

        var stopwatch = Stopwatch.StartNew();
        using var response = await _httpClient.PostAsJsonAsync(url, payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
            var detail = ExtractErrorDetail(body);
            _logger.LogWarning(
                "Gemini extraction failed with {StatusCode}: {Detail}",
                (int)response.StatusCode,
                detail);

            throw new AppException(
                $"The Gemini provider rejected the request ({(int)response.StatusCode}). {detail}",
                502);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            var builder = new StringBuilder();
            if (root.TryGetProperty("candidates", out var candidates)
                && candidates.ValueKind == JsonValueKind.Array
                && candidates.GetArrayLength() > 0
                && candidates[0].TryGetProperty("content", out var content)
                && content.TryGetProperty("parts", out var parts)
                && parts.ValueKind == JsonValueKind.Array)
            {
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var partText)
                        && partText.ValueKind == JsonValueKind.String)
                    {
                        builder.Append(partText.GetString());
                    }
                }
            }

            var answer = builder.ToString().Trim();
            if (answer.Length == 0)
            {
                var finishReason = root.TryGetProperty("candidates", out var retryCandidates)
                    && retryCandidates.ValueKind == JsonValueKind.Array
                    && retryCandidates.GetArrayLength() > 0
                    && retryCandidates[0].TryGetProperty("finishReason", out var reason)
                    ? reason.GetString()
                    : null;

                throw new AppException(
                    finishReason is null
                        ? "The Gemini provider returned an empty extraction."
                        : $"The Gemini provider returned no text (finish reason: {finishReason}).",
                    502);
            }

            int? inputTokens = null;
            int? outputTokens = null;
            if (root.TryGetProperty("usageMetadata", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                if (usage.TryGetProperty("promptTokenCount", out var promptTokens)
                    && promptTokens.TryGetInt32(out var input))
                {
                    inputTokens = input;
                }

                if (usage.TryGetProperty("candidatesTokenCount", out var candidateTokens)
                    && candidateTokens.TryGetInt32(out var output))
                {
                    outputTokens = output;
                }
            }

            return new AiExtractionResult(
                answer,
                "Gemini",
                model,
                inputTokens,
                outputTokens,
                (int)stopwatch.ElapsedMilliseconds);
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not read the Gemini response.");
            throw new AppException("The Gemini provider returned an unexpected response.", 502);
        }
    }

    private static string ExtractErrorDetail(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("message", out var message)
                && message.ValueKind == JsonValueKind.String)
            {
                return Truncate(message.GetString(), 300);
            }
        }
        catch (JsonException)
        {
            // Fall through to the raw body.
        }

        return Truncate(body, 300);
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "No details were returned.";
        }

        var text = value.Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
