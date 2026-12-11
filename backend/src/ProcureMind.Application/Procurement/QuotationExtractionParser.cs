using System.Globalization;
using System.Text.Json;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// Tolerant parser for LLM quotation extraction output. Independently recalculates
/// totals so an inconsistent document is flagged instead of trusted.
/// </summary>
public static class QuotationExtractionParser
{
    private const decimal Tolerance = 0.5m;

    public static QuotationExtractionDraftDto Parse(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            throw new InvalidOperationException("The AI response was empty.");
        }

        var payload = StripFences(rawJson);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(payload);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The AI response was not valid JSON.");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("The AI response was not a JSON object.");
            }

            var items = ReadItems(root);
            var warnings = new List<string>(ReadStringArray(root, "warnings"));

            if (items.Count == 0)
            {
                warnings.Add("No line items were found in the document.");
            }

            var subtotal = ReadDecimal(root, "subtotal", "subTotal", "sub_total");
            var taxTotal = ReadDecimal(root, "taxTotal", "tax", "taxAmount", "tax_amount", "totalTax");
            var discountTotal = ReadDecimal(root, "discountTotal", "discount", "discountAmount");
            var grandTotal = ReadDecimal(root, "grandTotal", "grand_total", "total", "totalAmount", "amountDue");

            var computedSubtotal = items.Sum(item => (item.Quantity ?? 0m) * (item.UnitPrice ?? 0m));
            var computedTax = items.Sum(item => (item.Quantity ?? 0m) * (item.UnitPrice ?? 0m) * ((item.TaxRate ?? 0m) / 100m));
            var computedDiscount = items.Sum(item => item.Discount ?? 0m);
            var computedGrandTotal = QuotationCalculator.CalculateGrandTotal(
                computedSubtotal,
                computedTax,
                computedDiscount);

            var mismatches = new List<string>();
            AddMismatch(mismatches, "Subtotal", subtotal, computedSubtotal, items.Count);
            AddMismatch(mismatches, "Tax total", taxTotal, computedTax, items.Count);
            AddMismatch(mismatches, "Discount total", discountTotal, computedDiscount, items.Count);
            AddMismatch(mismatches, "Grand total", grandTotal, computedGrandTotal, items.Count);

            return new QuotationExtractionDraftDto(
                ReadString(root, "vendorName", "vendor_name", "vendor", "supplierName", "supplier_name"),
                ReadString(root, "quotationNumber", "quotation_number", "quoteNumber", "quote_number", "number"),
                ReadString(root, "currency", "currencyCode", "currency_code"),
                ReadDate(root, "quotationDate", "quotation_date", "date"),
                ReadDate(root, "expiryDate", "expiry_date", "validUntil", "valid_until"),
                items,
                ReadInt(root, "deliveryDays", "delivery_days", "leadTimeDays", "lead_time_days"),
                ReadInt(root, "warrantyMonths", "warranty_months", "warranty"),
                ReadString(root, "paymentTerms", "payment_terms", "terms"),
                subtotal,
                taxTotal,
                discountTotal,
                grandTotal,
                warnings,
                mismatches);
        }
    }

    private static void AddMismatch(
        List<string> mismatches,
        string label,
        decimal? declared,
        decimal computed,
        int itemCount)
    {
        if (itemCount == 0 || declared is null)
        {
            return;
        }

        if (Math.Abs(declared.Value - computed) > Tolerance)
        {
            mismatches.Add(
                $"{label} is {declared.Value:0.##} on the document but the extracted items add up to {computed:0.##}.");
        }
    }

    private static List<QuotationExtractionItemDto> ReadItems(JsonElement root)
    {
        var items = new List<QuotationExtractionItemDto>();

        if (!TryGet(root, "items", out var array)
            && !TryGet(root, "lineItems", out array)
            && !TryGet(root, "line_items", out array))
        {
            return items;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            return items;
        }

        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var quantity = ReadDecimal(element, "quantity", "qty", "qtyOrdered");
            var unitPrice = ReadDecimal(element, "unitPrice", "unit_price", "price", "rate");
            var taxRate = ReadDecimal(element, "taxRate", "tax_rate", "taxPercent", "tax_percent", "gstRate");
            var discount = ReadDecimal(element, "discount", "discountAmount", "discount_amount");
            var lineTotal = ReadDecimal(element, "lineTotal", "line_total", "amount", "total", "extendedPrice");

            if (lineTotal is null && quantity is not null && unitPrice is not null)
            {
                lineTotal = QuotationCalculator.CalculateLineTotal(
                    quantity.Value,
                    unitPrice.Value,
                    taxRate ?? 0m,
                    discount ?? 0m);
            }

            items.Add(new QuotationExtractionItemDto(
                ReadString(element, "description", "item", "name", "itemName") ?? "Unnamed item",
                quantity,
                unitPrice,
                taxRate,
                discount,
                lineTotal,
                ReadDecimal(element, "confidence"),
                ReadString(element, "evidence", "sourceText", "source_text")));
        }

        return items;
    }

    private static string StripFences(string raw)
    {
        var text = raw.Trim();

        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLineEnd = text.IndexOf('\n');
            if (firstLineEnd >= 0)
            {
                text = text[(firstLineEnd + 1)..];
            }

            var closing = text.LastIndexOf("```", StringComparison.Ordinal);
            if (closing >= 0)
            {
                text = text[..closing];
            }
        }

        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            text = text[start..(end + 1)];
        }

        return text.Trim();
    }

    private static bool TryGet(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out value))
        {
            return true;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? ReadString(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGet(element, name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString();
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            }
        }

        return null;
    }

    private static decimal? ReadDecimal(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(element, name, out var value))
            {
                continue;
            }

            switch (value.ValueKind)
            {
                case JsonValueKind.Number when value.TryGetDecimal(out var number):
                    return number;
                case JsonValueKind.String:
                    var text = value.GetString();
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        return null;
                    }

                    var cleaned = new string(text
                        .Where(character => char.IsDigit(character) || character is '.' or '-' or ',')
                        .ToArray())
                        .Replace(",", string.Empty);

                    return decimal.TryParse(
                        cleaned,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var parsed)
                        ? parsed
                        : null;
            }
        }

        return null;
    }

    private static int? ReadInt(JsonElement element, params string[] names)
    {
        var value = ReadDecimal(element, names);
        return value is null ? null : (int)Math.Round(value.Value);
    }

    private static DateOnly? ReadDate(JsonElement element, params string[] names)
    {
        var text = ReadString(element, names);
        if (text is null)
        {
            return null;
        }

        if (DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTime)
            ? DateOnly.FromDateTime(dateTime)
            : null;
    }

    private static List<string> ReadStringArray(JsonElement element, string name)
    {
        var values = new List<string>();
        if (!TryGet(element, name, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return values;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var text = item.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    values.Add(text.Trim());
                }
            }
        }

        return values;
    }
}
