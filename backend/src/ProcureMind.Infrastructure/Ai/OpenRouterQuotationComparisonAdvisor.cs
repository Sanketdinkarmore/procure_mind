using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

public class OpenRouterQuotationComparisonAdvisor : IQuotationComparisonAdvisor
{
    private readonly HttpClient _httpClient;
    private readonly OpenRouterOptions _options;
    private readonly ILogger<OpenRouterQuotationComparisonAdvisor> _logger;

    public OpenRouterQuotationComparisonAdvisor(
        HttpClient httpClient,
        IOptions<OpenRouterOptions> options,
        ILogger<OpenRouterQuotationComparisonAdvisor> logger)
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
                "AI comparison is not configured. Set AI:OpenRouter:ApiKey (environment variable AI__OpenRouter__ApiKey) to enable it.",
                503);
        }

        var model = string.IsNullOrWhiteSpace(_options.Model)
            ? new OpenRouterOptions().Model
            : _options.Model.Trim();

        var factSheet = factSheetJson.Length > _options.MaxInputCharacters
            ? factSheetJson[.._options.MaxInputCharacters]
            : factSheetJson;

        var payload = new
        {
            model,
            temperature = 0,
            max_tokens = 1500,
            messages = new object[]
            {
                new { role = "system", content = QuotationComparisonPrompt.System },
                new { role = "user", content = QuotationComparisonPrompt.BuildUserPrompt(factSheet) }
            }
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_options.BaseUrl.TrimEnd('/')}/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
        request.Headers.TryAddWithoutValidation(
            "HTTP-Referer",
            string.IsNullOrWhiteSpace(_options.SiteUrl) ? "http://localhost:5173" : _options.SiteUrl);
        request.Headers.TryAddWithoutValidation("X-Title", _options.AppName);
        request.Content = JsonContent.Create(payload);

        var stopwatch = Stopwatch.StartNew();
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "OpenRouter comparison failed with {StatusCode}.",
                (int)response.StatusCode);

            throw new AppException(
                $"The AI provider rejected the comparison request ({(int)response.StatusCode}).",
                502);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            var content = root
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            if (string.IsNullOrWhiteSpace(content))
            {
                throw new AppException("The AI provider returned an empty comparison.", 502);
            }

            int? inputTokens = null;
            int? outputTokens = null;
            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                if (usage.TryGetProperty("prompt_tokens", out var promptTokens)
                    && promptTokens.TryGetInt32(out var input))
                {
                    inputTokens = input;
                }

                if (usage.TryGetProperty("completion_tokens", out var completionTokens)
                    && completionTokens.TryGetInt32(out var output))
                {
                    outputTokens = output;
                }
            }

            return new QuotationComparisonProviderResult(
                content,
                "OpenRouter",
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
            _logger.LogWarning(exception, "Could not read the OpenRouter comparison response.");
            throw new AppException("The AI provider returned an unexpected response.", 502);
        }
    }
}
