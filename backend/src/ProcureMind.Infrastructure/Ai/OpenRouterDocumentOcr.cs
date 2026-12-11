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
/// Vision OCR through OpenRouter's OpenAI-compatible API. Used only as the fallback
/// when the Gemini OCR call fails, so a single provider outage does not block a
/// scanned quotation.
/// </summary>
public class OpenRouterDocumentOcr : IDocumentOcr
{
    private const string Instructions =
        "Transcribe every piece of text in this quotation exactly as written, preserving line " +
        "breaks and table rows. Do not summarise, translate, explain or invent anything. Return " +
        "only the transcribed text.";

    private readonly HttpClient _httpClient;
    private readonly OpenRouterOptions _options;
    private readonly ILogger<OpenRouterDocumentOcr> _logger;

    public OpenRouterDocumentOcr(
        HttpClient httpClient,
        IOptions<OpenRouterOptions> options,
        ILogger<OpenRouterDocumentOcr> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> ExtractTextAsync(
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new AppException(
                "The fallback OCR provider is not configured. Set AI:OpenRouter:ApiKey " +
                "(environment variable AI__OpenRouter__ApiKey) to enable it.",
                503);
        }

        // OCR needs an image-capable model; the text-comparison model is not valid here.
        var model = string.IsNullOrWhiteSpace(_options.OcrModel)
            ? new OpenRouterOptions().OcrModel
            : _options.OcrModel.Trim();

        var dataUrl = $"data:{contentType};base64,{Convert.ToBase64String(content.Span)}";

        var payload = new
        {
            model,
            temperature = 0,
            max_tokens = 4000,
            messages = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = Instructions },
                        new { type = "image_url", image_url = new { url = dataUrl } }
                    }
                }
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
                "OpenRouter OCR failed with {StatusCode}: {Detail}",
                (int)response.StatusCode,
                Truncate(body, 300));

            throw new AppException(
                $"The fallback OCR provider rejected the file ({(int)response.StatusCode}).",
                502);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var transcript = document.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString()?.Trim();

            if (string.IsNullOrWhiteSpace(transcript))
            {
                throw new AppException(
                    "No text could be read from this document. Upload a clearer scan or a text-based PDF.",
                    422);
            }

            _logger.LogInformation(
                "OpenRouter OCR completed in {Duration} ms.",
                stopwatch.ElapsedMilliseconds);

            return transcript;
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not read the OpenRouter OCR response.");
            throw new AppException("The fallback OCR provider returned an unexpected response.", 502);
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
