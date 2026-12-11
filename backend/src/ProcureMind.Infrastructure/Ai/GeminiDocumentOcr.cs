using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// OCR fallback powered by Gemini multimodal input. Used only when a PDF has no
/// selectable text or the uploaded quotation is an image. A missing key fails with
/// a clear configuration message instead of breaking the extraction flow.
/// </summary>
public class GeminiDocumentOcr : IDocumentOcr
{
    private const string Instructions =
        "Transcribe every piece of text in this quotation exactly as written, preserving line " +
        "breaks and table rows. Do not summarise, translate, explain or invent anything. Return " +
        "only the transcribed text.";

    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;
    private readonly ILogger<GeminiDocumentOcr> _logger;

    public GeminiDocumentOcr(
        HttpClient httpClient,
        IOptions<GeminiOptions> options,
        ILogger<GeminiDocumentOcr> logger)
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
                "OCR is needed for this file, but it is not configured. Set AI:Gemini:ApiKey " +
                "(environment variable AI__Gemini__ApiKey) to enable scanned-document extraction.",
                503);
        }

        var model = string.IsNullOrWhiteSpace(_options.Model) ? new GeminiOptions().Model : _options.Model.Trim();
        var payload = new
        {
            contents = new object[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = Instructions },
                        new
                        {
                            inlineData = new
                            {
                                mimeType = contentType,
                                data = Convert.ToBase64String(content.Span)
                            }
                        }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0,
                maxOutputTokens = 8192
            }
        };

        var url =
            $"{_options.BaseUrl.TrimEnd('/')}/models/{Uri.EscapeDataString(model)}:generateContent" +
            $"?key={Uri.EscapeDataString(_options.ApiKey.Trim())}";

        using var response = await _httpClient.PostAsJsonAsync(url, payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Gemini OCR failed with {StatusCode}: {Detail}",
                (int)response.StatusCode,
                Truncate(body, 300));

            throw new AppException(
                $"The OCR provider rejected the file ({(int)response.StatusCode}).",
                502);
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var builder = new StringBuilder();

            if (document.RootElement.TryGetProperty("candidates", out var candidates)
                && candidates.ValueKind == JsonValueKind.Array
                && candidates.GetArrayLength() > 0
                && candidates[0].TryGetProperty("content", out var responseContent)
                && responseContent.TryGetProperty("parts", out var parts)
                && parts.ValueKind == JsonValueKind.Array)
            {
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    {
                        builder.Append(text.GetString());
                    }
                }
            }

            var transcript = builder.ToString().Trim();
            if (transcript.Length == 0)
            {
                throw new AppException(
                    "No text could be read from this document. Upload a clearer scan or a text-based PDF.",
                    422);
            }

            return transcript;
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not read the OCR response.");
            throw new AppException("The OCR provider returned an unexpected response.", 502);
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
