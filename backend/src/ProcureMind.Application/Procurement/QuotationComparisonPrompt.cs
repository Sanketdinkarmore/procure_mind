using System.Text.Json;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public static class QuotationComparisonPrompt
{
    public const string Version = "quotation-compare-v1";

    public const string System = """
        You compare vendor quotations for a procurement RFQ and explain the differences.
        The user message contains a FACT SHEET generated from the procurement database.
        It is the only source of truth.

        Rules:
        - Never invent prices, totals, delivery times, warranties, payment terms, dates or vendor names.
        - Use only quotationId values present in the fact sheet. Never reference another RFQ or quotation.
        - If a fact is missing, say it is missing; do not guess a value.
        - Do not perform currency conversion.
        - Do not approve, select or commit anything; a human decides.
        - Reply with ONE JSON object and nothing else.

        JSON shape:
        {
          "recommendation": {
            "quotationId": "guid from the fact sheet",
            "vendorId": "guid from the fact sheet",
            "reason": "short evidence-based explanation"
          },
          "comparisons": [
            {
              "quotationId": "guid from the fact sheet",
              "advantages": [string],
              "disadvantages": [string],
              "risks": [string]
            }
          ],
          "tradeoffs": [string],
          "requiresHumanReview": true
        }
        """;

    public static string BuildUserPrompt(string factSheetJson) =>
        $"""
        Fact sheet (authoritative, do not add values):
        {factSheetJson}

        Return the JSON object described in your instructions.
        """;
}

/// <summary>
/// Builds the AI fact sheet from the deterministic evaluation. Only persisted values
/// and deterministic missing-fact flags are sent, so the model never sees a guess.
/// </summary>
public static class QuotationComparisonFactSheet
{
    public static string Build(
        Rfq rfq,
        QuotationComparisonEvaluation evaluation,
        DateOnly today)
    {
        var payload = new
        {
            rfqId = rfq.Id,
            rfqNumber = rfq.RfqNumber,
            currency = rfq.CurrencyCode,
            closingDate = rfq.ClosingDate,
            today,
            requestedItems = rfq.Items
                .OrderBy(item => item.CreatedAtUtc)
                .Select(item => new
                {
                    description = item.Description,
                    quantity = item.Quantity,
                    unitOfMeasure = item.UnitOfMeasure
                }),
            quotations = evaluation.Quotations.Select(quotation => new
            {
                quotationId = quotation.QuotationId,
                vendorId = quotation.VendorId,
                vendorName = quotation.VendorName,
                currency = quotation.CurrencyCode,
                grandTotal = quotation.GrandTotal,
                deliveryDays = quotation.DeliveryDays,
                warrantyMonths = quotation.WarrantyMonths,
                paymentTerms = quotation.PaymentTerms,
                expiryDate = quotation.ExpiryDate,
                isComplete = quotation.IsComplete,
                isComparable = quotation.IsComparable,
                rank = quotation.Rank,
                missingInformation = quotation.MissingInformation,
                warnings = quotation.Warnings,
                items = quotation.MatchedItems.Values
                    .Select(item => new
                    {
                        description = item.Description,
                        quantity = item.Quantity,
                        unitPrice = item.UnitPrice,
                        lineTotal = item.LineTotal
                    })
            })
        };

        return JsonSerializer.Serialize(payload);
    }
}
