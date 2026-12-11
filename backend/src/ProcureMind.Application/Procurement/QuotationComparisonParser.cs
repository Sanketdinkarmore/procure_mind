using System.Text.Json;
using ProcureMind.Application.Common;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// Validates the model's comparison answer. A recommendation survives only if it
/// points at a quotation that belongs to this RFQ; everything else is discarded.
/// </summary>
public static class QuotationComparisonParser
{
    private const int MaxNotes = 20;
    private const int MaxNoteLength = 500;

    public static AiRecommendationContentDto Parse(
        string rawJson,
        IReadOnlyDictionary<Guid, Guid> quotationVendors)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            throw Invalid("The AI provider returned an empty recommendation.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(ExtractJsonObject(rawJson));
        }
        catch (JsonException)
        {
            throw Invalid("The AI provider returned malformed JSON.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("recommendation", out var recommendation)
                || recommendation.ValueKind != JsonValueKind.Object)
            {
                throw Invalid("The AI response did not contain a recommendation.");
            }

            if (!TryReadGuid(recommendation, "quotationId", out var quotationId)
                || !quotationVendors.TryGetValue(quotationId, out var expectedVendorId))
            {
                throw Invalid("The AI recommendation did not reference a quotation from this RFQ.");
            }

            if (TryReadGuid(recommendation, "vendorId", out var vendorId)
                && vendorId != expectedVendorId)
            {
                throw Invalid("The AI recommendation paired the quotation with the wrong vendor.");
            }

            var reason = ReadString(recommendation, "reason");
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw Invalid("The AI recommendation did not include a reason.");
            }

            var notes = new List<AiRecommendationNoteDto>();
            if (root.TryGetProperty("comparisons", out var comparisons)
                && comparisons.ValueKind == JsonValueKind.Array)
            {
                foreach (var comparison in comparisons.EnumerateArray())
                {
                    if (comparison.ValueKind != JsonValueKind.Object
                        || !TryReadGuid(comparison, "quotationId", out var noteQuotationId)
                        || !quotationVendors.ContainsKey(noteQuotationId))
                    {
                        continue;
                    }

                    notes.Add(new AiRecommendationNoteDto(
                        noteQuotationId,
                        ReadStringArray(comparison, "advantages"),
                        ReadStringArray(comparison, "disadvantages"),
                        ReadStringArray(comparison, "risks")));
                }
            }

            return new AiRecommendationContentDto(
                quotationId,
                expectedVendorId,
                Truncate(reason, MaxNoteLength),
                notes,
                ReadStringArray(root, "tradeoffs"),
                RequiresHumanReview: true);
        }
    }

    /// <summary>Models sometimes wrap JSON in prose or a code fence; keep only the object.</summary>
    private static string ExtractJsonObject(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');

        return start >= 0 && end > start
            ? raw[start..(end + 1)]
            : raw;
    }

    private static bool TryReadGuid(JsonElement element, string propertyName, out Guid value)
    {
        value = Guid.Empty;

        return element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            && Guid.TryParse(property.GetString(), out value);
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()?.Trim()
            : null;

    private static IReadOnlyList<string> ReadStringArray(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property)
            || property.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return property
            .EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()?.Trim())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => Truncate(item!, MaxNoteLength))
            .Take(MaxNotes)
            .ToList();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static AppException Invalid(string message) => new(message, 502);
}
