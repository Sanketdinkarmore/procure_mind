namespace ProcureMind.Application.Procurement;

/// <summary>
/// Versioned prompts for structured quotation extraction. Kept separate from
/// business logic so the prompt version stored with each extraction is meaningful.
/// </summary>
public static class QuotationExtractionPrompt
{
    public const string Version = "quotation-extract-v1";

    public const string System = """
        You extract structured data from vendor quotations for a procurement system.
        Reply with ONE JSON object and nothing else. Use null for unknown values and never invent data.
        Return numbers as JSON numbers without currency symbols or thousands separators.
        Dates must use YYYY-MM-DD.

        JSON shape:
        {
          "documentType": "quotation",
          "vendorName": string|null,
          "quotationNumber": string|null,
          "currency": string|null,
          "quotationDate": "YYYY-MM-DD"|null,
          "expiryDate": "YYYY-MM-DD"|null,
          "items": [
            {
              "description": string,
              "quantity": number|null,
              "unitPrice": number|null,
              "taxRate": number|null,
              "discount": number|null,
              "lineTotal": number|null,
              "confidence": number,
              "evidence": string|null
            }
          ],
          "deliveryDays": number|null,
          "warrantyMonths": number|null,
          "paymentTerms": string|null,
          "subtotal": number|null,
          "taxTotal": number|null,
          "discountTotal": number|null,
          "grandTotal": number|null,
          "warnings": [string]
        }

        Rules:
        - Copy subtotal, taxes, discounts and grand total exactly as printed; do not recalculate them.
        - If a line shows quantity and unit price but no line total, omit lineTotal instead of guessing.
        - Tax rates are percentages (18 means 18%), not fractions.
        - confidence is between 0 and 1 for each line.
        - Put anything ambiguous, missing or unreadable in warnings.
        - Only extract quotation data. Ignore marketing text, bank details and terms unrelated to the fields.
        """;

    public static string BuildUserPrompt(string documentName, string documentText) =>
        $"""
        Quotation document: {documentName}

        Extracted document text:
        ---
        {documentText}
        ---

        Return the JSON object for this quotation.
        """;
}
