using System.Globalization;
using System.Text;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// Deterministic quotation comparison. Every monetary figure and every missing-fact
/// flag is computed here from persisted records; no AI output influences the result.
/// </summary>
public static class QuotationComparisonEngine
{
    private const decimal TotalTolerance = 0.01m;

    public static QuotationComparisonEvaluation Compare(
        Rfq rfq,
        IReadOnlyList<Quotation> quotations,
        IReadOnlyDictionary<Guid, Vendor> vendors,
        DateOnly today)
    {
        var evaluations = quotations
            .OrderBy(quotation => quotation.CreatedAtUtc)
            .Select(quotation => Evaluate(
                rfq,
                quotation,
                vendors.GetValueOrDefault(quotation.VendorId),
                today))
            .ToList();

        var comparable = evaluations
            .Where(evaluation => evaluation.IsComparable)
            .OrderBy(evaluation => evaluation.GrandTotal)
            .ThenBy(evaluation => evaluation.DeliveryDays ?? int.MaxValue)
            .ThenByDescending(evaluation => evaluation.WarrantyMonths ?? 0)
            .ThenBy(evaluation => evaluation.QuotationId)
            .ToList();

        var ranked = new List<ComparisonQuotationEvaluation>(evaluations.Count);
        foreach (var evaluation in evaluations)
        {
            var rank = comparable.FindIndex(item => item.QuotationId == evaluation.QuotationId) + 1;
            ranked.Add(evaluation with
            {
                Rank = rank,
                IsCheapest = rank == 1
            });
        }

        var rows = BuildItemRows(rfq, ranked);

        var missing = new List<string>();
        if (quotations.Count == 0)
        {
            missing.Add("No quotations have been recorded for this RFQ.");
        }
        else if (quotations.Count == 1)
        {
            missing.Add("Only one quotation is available, so the comparison is not competitive.");
        }

        var quotedVendorIds = quotations.Select(quotation => quotation.VendorId).ToHashSet();
        foreach (var invitation in rfq.Vendors.Where(item => !quotedVendorIds.Contains(item.VendorId)))
        {
            var name = vendors.TryGetValue(invitation.VendorId, out var invited)
                ? invited.LegalName
                : invitation.VendorId.ToString();
            missing.Add($"No quotation has been recorded from {name}.");
        }

        if (quotations.Count > 0 && comparable.Count == 0)
        {
            missing.Add(
                "No quotation is complete and comparable yet; review the missing information per vendor.");
        }

        var recommended = comparable.FirstOrDefault();

        return new QuotationComparisonEvaluation(
            ranked,
            rows,
            missing,
            recommended?.QuotationId,
            recommended is null ? null : BuildRecommendationBasis(recommended));
    }

    private static ComparisonQuotationEvaluation Evaluate(
        Rfq rfq,
        Quotation quotation,
        Vendor? vendor,
        DateOnly today)
    {
        var missing = new List<string>();
        var warnings = new List<string>();
        var matched = new Dictionary<Guid, QuotationItem>();

        var expired = quotation.ExpiryDate is { } expiry && expiry < today;
        if (expired)
        {
            warnings.Add($"Quotation expired on {quotation.ExpiryDate:yyyy-MM-dd}.");
        }

        if (!string.Equals(quotation.CurrencyCode, rfq.CurrencyCode, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add(
                $"Quoted in {quotation.CurrencyCode} while the RFQ is in {rfq.CurrencyCode}; "
                + "amounts are not converted, so totals are not directly comparable.");
        }

        if (quotation.Status is QuotationStatus.Withdrawn or QuotationStatus.Rejected)
        {
            warnings.Add($"Quotation status is {quotation.Status}.");
        }

        if (quotation.Items.Count == 0)
        {
            missing.Add("No quoted line items were recorded.");
        }

        foreach (var rfqItem in rfq.Items.OrderBy(item => item.CreatedAtUtc))
        {
            var quotedItem = FindQuotedItem(quotation, rfqItem);
            if (quotedItem is null)
            {
                missing.Add($"No quoted line for “{rfqItem.Description}”.");
                continue;
            }

            matched[rfqItem.Id] = quotedItem;

            if (quotedItem.Quantity != rfqItem.Quantity)
            {
                warnings.Add(
                    $"Quoted quantity {Format(quotedItem.Quantity)} for “{rfqItem.Description}” "
                    + $"differs from the requested {Format(rfqItem.Quantity)}.");
            }
        }

        if (quotation.DeliveryDays is null)
        {
            missing.Add("Delivery time is not stated.");
        }

        if (quotation.WarrantyMonths is null)
        {
            missing.Add("Warranty is not stated.");
        }

        if (string.IsNullOrWhiteSpace(quotation.PaymentTerms))
        {
            missing.Add("Payment terms are not stated.");
        }

        if (quotation.ExpiryDate is null)
        {
            missing.Add("Quotation expiry is not stated.");
        }

        var calculatedItemTotal = quotation.Items.Sum(item => item.LineTotal);
        if (calculatedItemTotal > 0
            && Math.Abs(calculatedItemTotal - quotation.GrandTotal) > TotalTolerance)
        {
            warnings.Add(
                $"Grand total {Format(quotation.GrandTotal)} {quotation.CurrencyCode} differs from the "
                + $"line-item total {Format(calculatedItemTotal)} {quotation.CurrencyCode}.");
        }

        if (quotation.GrandTotal <= 0)
        {
            warnings.Add("Grand total is zero or negative.");
        }

        var isComplete = missing.Count == 0;
        var isComparable = isComplete && warnings.Count == 0;

        return new ComparisonQuotationEvaluation(
            quotation.Id,
            quotation.VendorId,
            vendor?.VendorCode ?? string.Empty,
            vendor?.LegalName ?? "Unknown vendor",
            quotation.CurrencyCode,
            quotation.Subtotal,
            quotation.TaxTotal,
            quotation.DiscountTotal,
            quotation.GrandTotal,
            calculatedItemTotal,
            quotation.DeliveryDays,
            quotation.WarrantyMonths,
            quotation.PaymentTerms,
            quotation.ExpiryDate,
            expired,
            isComplete,
            isComparable,
            0,
            false,
            matched,
            missing,
            warnings);
    }

    private static IReadOnlyList<ComparisonItemRowDto> BuildItemRows(
        Rfq rfq,
        IReadOnlyList<ComparisonQuotationEvaluation> quotations)
    {
        return rfq.Items
            .OrderBy(item => item.CreatedAtUtc)
            .Select(rfqItem =>
            {
                var cells = quotations.Select(quotation =>
                {
                    if (!quotation.MatchedItems.TryGetValue(rfqItem.Id, out var quoted))
                    {
                        return new ComparisonItemCellDto(
                            quotation.QuotationId,
                            null,
                            null,
                            null,
                            true,
                            false);
                    }

                    return new ComparisonItemCellDto(
                        quotation.QuotationId,
                        quoted.Quantity,
                        quoted.UnitPrice,
                        quoted.LineTotal,
                        false,
                        quoted.Quantity != rfqItem.Quantity);
                }).ToList();

                return new ComparisonItemRowDto(
                    rfqItem.Id,
                    rfqItem.Description,
                    rfqItem.Quantity,
                    rfqItem.UnitOfMeasure,
                    rfqItem.TargetUnitPrice,
                    cells);
            })
            .ToList();
    }

    private static QuotationItem? FindQuotedItem(Quotation quotation, RfqItem rfqItem)
    {
        if (rfqItem.SourcePurchaseRequestItemId is { } sourceId)
        {
            var byReference = quotation.Items
                .FirstOrDefault(item => item.MatchedPurchaseRequestItemId == sourceId);
            if (byReference is not null)
            {
                return byReference;
            }
        }

        var requested = Normalize(rfqItem.Description);

        var exact = quotation.Items
            .FirstOrDefault(item => Normalize(item.Description) == requested);
        if (exact is not null)
        {
            return exact;
        }

        if (requested.Length < 5)
        {
            return null;
        }

        return quotation.Items.FirstOrDefault(item =>
        {
            var quoted = Normalize(item.Description);
            return quoted.Length >= 5
                && (quoted.Contains(requested, StringComparison.Ordinal)
                    || requested.Contains(quoted, StringComparison.Ordinal));
        });
    }

    private static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
            else if (char.IsWhiteSpace(character))
            {
                builder.Append(' ');
            }
        }

        return string.Join(
            ' ',
            builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string BuildRecommendationBasis(ComparisonQuotationEvaluation evaluation)
    {
        var delivery = evaluation.DeliveryDays is { } days
            ? $"{days} day(s) delivery"
            : "delivery not stated";

        var warranty = evaluation.WarrantyMonths is { } months
            ? $"{months} month warranty"
            : "warranty not stated";

        return $"Lowest total among complete, same-currency, unexpired quotations: "
            + $"{Format(evaluation.GrandTotal)} {evaluation.CurrencyCode} ({delivery}, {warranty}). "
            + "Deterministic rule only — a procurement officer must confirm the selection.";
    }

    private static string Format(decimal value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);
}
