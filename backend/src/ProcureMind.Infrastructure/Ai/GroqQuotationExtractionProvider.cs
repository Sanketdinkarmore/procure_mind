using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// Groq's OpenAI-compatible chat completions API. The default first provider in the
/// Groq → OpenRouter → Gemini chain; the key never leaves the server.
/// </summary>
public class GroqQuotationExtractionProvider : IQuotationExtractionProvider, IStructuredExtractionProvider
{
    private readonly HttpClient _httpClient;
    private readonly GroqOptions _options;
    private readonly ILogger<GroqQuotationExtractionProvider> _logger;

    public GroqQuotationExtractionProvider(
        HttpClient httpClient,
        IOptions<GroqOptions> options,
        ILogger<GroqQuotationExtractionProvider> logger)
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
        AiJsonExtractionRequest extractionRequest,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new AppException(
                "AI extraction is not configured. Set AI:Groq:ApiKey (environment variable AI__Groq__ApiKey) to enable it.",
                503);
        }

        var model = string.IsNullOrWhiteSpace(_options.Model)
            ? new GroqOptions().Model
            : _options.Model.Trim();

        var text = extractionRequest.UserPrompt.Length > _options.MaxInputCharacters
            ? extractionRequest.UserPrompt[.._options.MaxInputCharacters]
            : extractionRequest.UserPrompt;

        var payload = new
        {
            model,
            temperature = 0,
            max_tokens = 2000,
            messages = new object[]
            {
                new { role = "system", content = extractionRequest.SystemPrompt },
                new { role = "user", content = text }
            }
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_options.BaseUrl.TrimEnd('/')}/chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
        request.Content = JsonContent.Create(payload);

        var stopwatch = Stopwatch.StartNew();
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        stopwatch.Stop();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Groq extraction failed with {StatusCode}: {Detail}",
                (int)response.StatusCode,
                Truncate(body, 300));

            throw new AppException(
                $"The Groq provider rejected the request ({(int)response.StatusCode}).",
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
                throw new AppException("The Groq provider returned an empty extraction.", 502);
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

            return new AiExtractionResult(
                content,
                "Groq",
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
            _logger.LogWarning(exception, "Could not read the Groq response.");
            throw new AppException("The Groq provider returned an unexpected response.", 502);
        }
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
