using ProcureMind.Application.Common;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// Business rules for creating, staffing and issuing an RFQ. Kept free of persistence
/// so they can be unit tested and reused by the service.
/// </summary>
public static class RfqRules
{
    public static void EnsureRequestCanBeSourced(PurchaseRequestStatus status)
    {
        if (status != PurchaseRequestStatus.Approved)
        {
            throw new AppException(
                "Only an approved purchase request can be sourced through an RFQ.", 409);
        }
    }

    public static void EnsureClosingDate(DateOnly issueDate, DateOnly closingDate, DateOnly today)
    {
        if (closingDate < today)
        {
            throw new AppException("The closing date cannot be in the past.");
        }

        if (closingDate <= issueDate)
        {
            throw new AppException("The closing date must be after the issue date.");
        }
    }

    /// <summary>Returns null when the vendor can be invited, otherwise the reason it cannot.</summary>
    public static string? VendorEligibilityError(VendorStatus status, bool allowInactive)
    {
        if (status == VendorStatus.Blocked)
        {
            return "Blocked vendors cannot be invited to an RFQ.";
        }

        if (status == VendorStatus.Inactive && !allowInactive)
        {
            return "Inactive vendors require an explicit override with a reason.";
        }

        return null;
    }

    public static void EnsureCanIssue(int vendorCount, DateOnly closingDate, DateOnly today)
    {
        if (vendorCount == 0)
        {
            throw new AppException("Invite at least one vendor before issuing the RFQ.", 409);
        }

        if (closingDate < today)
        {
            throw new AppException(
                "The closing date has passed. Update it before issuing the RFQ.", 409);
        }
    }

    public static void EnsureDraft(RfqStatus status, string action)
    {
        if (status != RfqStatus.Draft)
        {
            throw new AppException($"Only a draft RFQ can be {action}.", 409);
        }
    }
}
