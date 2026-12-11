using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

public class GeminiQuotationComparisonAdvisor : IQuotationComparisonAdvisor
{
    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;
    private readonly ILogger<GeminiQuotationComparisonAdvisor> _logger;

    public GeminiQuotationComparisonAdvisor(
        HttpClient httpClient,
        IOptions<GeminiOptions> options,
        ILogger<GeminiQuotationComparisonAdvisor> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<QuotationComparisonProviderResult> RecommendAsync(
        string factSheetJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new AppException(
                "AI comparison is not configured. Set AI:Gemini:ApiKey (environment variable AI__Gemini__ApiKey) to enable it.",
                503);
        }

        var model = string.IsNullOrWhiteSpace(_options.Model)
            ? new GeminiOptions().Model
            : _options.Model.Trim();

        var factSheet = factSheetJson.Length > _options.MaxInputCharacters
            ? factSheetJson[.._options.MaxInputCharacters]
            : factSheetJson;

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = QuotationComparisonPrompt.System } }
            },
            contents = new object[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = QuotationComparisonPrompt.BuildUserPrompt(factSheet) } }
                }
            },
            generationConfig = new
            {
                temperature = 0,
                maxOutputTokens = 2000,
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
            _logger.LogWarning(
                "Gemini comparison failed with {StatusCode}.",
                (int)response.StatusCode);

            throw new AppException(
                $"The Gemini provider rejected the comparison request ({(int)response.StatusCode}).",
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
                    if (part.TryGetProperty("text", out var text)
                        && text.ValueKind == JsonValueKind.String)
                    {
                        builder.Append(text.GetString());
                    }
                }
            }

            var answer = builder.ToString().Trim();
            if (answer.Length == 0)
            {
                throw new AppException("The Gemini provider returned an empty comparison.", 502);
            }

            int? inputTokens = null;
            int? outputTokens = null;
            if (root.TryGetProperty("usageMetadata", out var usage)
                && usage.ValueKind == JsonValueKind.Object)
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

            return new QuotationComparisonProviderResult(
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
            _logger.LogWarning(exception, "Could not read the Gemini comparison response.");
            throw new AppException("The Gemini provider returned an unexpected response.", 502);
        }
    }
}
