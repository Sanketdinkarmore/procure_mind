using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Loads the persisted quotations and vendors for an RFQ and runs the deterministic
/// engine once, so the comparison endpoint and the AI processor cannot drift apart.
/// </summary>
internal static class QuotationComparisonData
{
    public static async Task<QuotationComparisonEvaluation> EvaluateAsync(
        ProcureMindDbContext dbContext,
        Rfq rfq,
        CancellationToken cancellationToken)
    {
        var quotations = await dbContext.Quotations
            .AsNoTracking()
            .Include(entity => entity.Items)
            .Where(entity => entity.RfqId == rfq.Id)
            .ToListAsync(cancellationToken);

        var vendorIds = quotations
            .Select(quotation => quotation.VendorId)
            .Concat(rfq.Vendors.Select(invitation => invitation.VendorId))
            .Distinct()
            .ToList();

        var vendors = await dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, cancellationToken);

        return QuotationComparisonEngine.Compare(
            rfq,
            quotations,
            vendors,
            DateOnly.FromDateTime(DateTime.UtcNow));
    }
}
