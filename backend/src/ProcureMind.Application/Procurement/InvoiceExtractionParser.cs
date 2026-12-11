using System.Globalization;
using System.Text.Json;

namespace ProcureMind.Application.Procurement;

public sealed record ExtractedInvoiceItem(
    string Description,
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? TaxRate,
    decimal? LineTotal);

public sealed record ExtractedInvoice(
    string? InvoiceNumber,
    string? VendorName,
    string? PurchaseOrderNumber,
    string? Currency,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    IReadOnlyList<ExtractedInvoiceItem> Items,
    decimal? Subtotal,
    decimal? TaxTotal,
    decimal? DiscountTotal,
    decimal? GrandTotal,
    IReadOnlyList<string> Warnings);

/// <summary>Tolerant parser for the invoice extraction JSON. Never invents values.</summary>
public static class InvoiceExtractionParser
{
    public static ExtractedInvoice Parse(string? rawJson)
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

            var warnings = ReadStringArray(root, "warnings");
            var items = ReadItems(root);
            if (items.Count == 0)
            {
                warnings.Add("No line items were found in the document.");
            }

            return new ExtractedInvoice(
                ReadString(root, "invoiceNumber", "invoice_number", "number"),
                ReadString(root, "vendorName", "vendor_name", "vendor", "supplierName"),
                ReadString(root, "purchaseOrderNumber", "purchase_order_number", "poNumber", "po_number", "purchaseOrder"),
                ReadString(root, "currency", "currencyCode", "currency_code"),
                ReadDate(root, "invoiceDate", "invoice_date", "date"),
                ReadDate(root, "dueDate", "due_date", "paymentDueDate"),
                items,
                ReadDecimal(root, "subtotal", "subTotal", "sub_total", "netTotal"),
                ReadDecimal(root, "taxTotal", "tax", "taxAmount", "tax_amount", "totalTax"),
                ReadDecimal(root, "discountTotal", "discount", "discountAmount"),
                ReadDecimal(root, "grandTotal", "grand_total", "total", "totalAmount", "amountDue"),
                warnings);
        }
    }

    private static List<ExtractedInvoiceItem> ReadItems(JsonElement root)
    {
        var items = new List<ExtractedInvoiceItem>();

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

            var description = ReadString(element, "description", "item", "name");
            if (string.IsNullOrWhiteSpace(description))
            {
                continue;
            }

            items.Add(new ExtractedInvoiceItem(
                description.Trim(),
                ReadDecimal(element, "quantity", "qty"),
                ReadDecimal(element, "unitPrice", "unit_price", "price", "rate"),
                ReadDecimal(element, "taxRate", "tax_rate", "gstRate", "vatRate", "taxPercent"),
                ReadDecimal(element, "lineTotal", "line_total", "amount", "total")));
        }

        return items;
    }

    private static string? ReadString(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGet(root, name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var text = value.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return null;
    }

    private static decimal? ReadDecimal(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGet(root, name, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
            {
                return number;
            }

            if (value.ValueKind == JsonValueKind.String
                && decimal.TryParse(
                    value.GetString(),
                    NumberStyles.Number | NumberStyles.AllowCurrencySymbol,
                    CultureInfo.InvariantCulture,
                    out var parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static DateOnly? ReadDate(JsonElement root, params string[] names)
    {
        var text = ReadString(root, names);
        return DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    private static List<string> ReadStringArray(JsonElement root, string name)
    {
        var values = new List<string>();
        if (!TryGet(root, name, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return values;
        }

        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.String
                && element.GetString() is { Length: > 0 } text)
            {
                values.Add(text);
            }
        }

        return values;
    }

    private static bool TryGet(JsonElement root, string name, out JsonElement value)
    {
        foreach (var property in root.EnumerateObject())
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

    private static string StripFences(string rawJson)
    {
        var payload = rawJson.Trim();
        if (!payload.StartsWith("```", StringComparison.Ordinal))
        {
            return payload;
        }

        var firstLineEnd = payload.IndexOf('\n');
        if (firstLineEnd >= 0)
        {
            payload = payload[(firstLineEnd + 1)..];
        }

        if (payload.EndsWith("```", StringComparison.Ordinal))
        {
            payload = payload[..^3];
        }

        return payload.Trim();
    }
}
