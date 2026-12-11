namespace ProcureMind.Application.Procurement;

/// <summary>
/// Versioned prompt for vendor-invoice extraction. Amounts are copied from the
/// document; the backend recalculates totals during matching, never the model.
/// </summary>
public static class InvoiceExtractionPrompt
{
    public const string Version = "invoice-extract-v1";

    public const string System = """
        You extract structured data from vendor invoices for a procurement system.
        Reply with ONE JSON object and nothing else. Use null for unknown values and never invent data.
        Return numbers as JSON numbers without currency symbols or thousands separators.
        Dates must use YYYY-MM-DD.

        JSON shape:
        {
          "documentType": "invoice",
          "vendorName": string|null,
          "invoiceNumber": string|null,
          "purchaseOrderNumber": string|null,
          "currency": string|null,
          "invoiceDate": "YYYY-MM-DD"|null,
          "dueDate": "YYYY-MM-DD"|null,
          "items": [
            {
              "description": string,
              "quantity": number|null,
              "unitPrice": number|null,
              "taxRate": number|null,
              "lineTotal": number|null
            }
          ],
          "subtotal": number|null,
          "taxTotal": number|null,
          "discountTotal": number|null,
          "grandTotal": number|null,
          "warnings": [string]
        }

        Rules:
        - Copy subtotal, taxes, discounts and grand total exactly as printed; do not recalculate them.
        - Tax rates are percentages (18 means 18%), not fractions.
        - Put anything ambiguous, missing or unreadable in warnings.
        - Only extract invoice data. Ignore marketing text, bank details and terms unrelated to the fields.
        """;

    public static string BuildUserPrompt(string documentName, string documentText) =>
        $"""
        Invoice document: {documentName}

        Extracted document text:
        ---
        {documentText}
        ---

        Return the JSON object for this invoice.
        """;
}
