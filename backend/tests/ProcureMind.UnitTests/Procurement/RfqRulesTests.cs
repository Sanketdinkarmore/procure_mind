using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class RfqRulesTests
{
    [Fact]
    public void Only_an_approved_request_can_be_sourced()
    {
        RfqRules.EnsureRequestCanBeSourced(PurchaseRequestStatus.Approved);

        foreach (var status in Enum.GetValues<PurchaseRequestStatus>()
            .Where(status => status != PurchaseRequestStatus.Approved))
        {
            var error = Assert.Throws<AppException>(
                () => RfqRules.EnsureRequestCanBeSourced(status));

            Assert.Equal(409, error.StatusCode);
        }
    }

    [Fact]
    public void Closing_date_must_be_in_the_future_and_after_the_issue_date()
    {
        var today = new DateOnly(2026, 12, 3);

        RfqRules.EnsureClosingDate(today, today.AddDays(1), today);

        Assert.Throws<AppException>(
            () => RfqRules.EnsureClosingDate(today, today, today));
        Assert.Throws<AppException>(
            () => RfqRules.EnsureClosingDate(today, today.AddDays(-1), today));
    }

    [Fact]
    public void Blocked_vendors_can_never_be_invited()
    {
        var error = RfqRules.VendorEligibilityError(VendorStatus.Blocked, allowInactive: true);

        Assert.NotNull(error);
    }

    [Fact]
    public void Inactive_vendors_need_an_override()
    {
        Assert.NotNull(RfqRules.VendorEligibilityError(VendorStatus.Inactive, allowInactive: false));
        Assert.Null(RfqRules.VendorEligibilityError(VendorStatus.Inactive, allowInactive: true));
    }

    [Theory]
    [InlineData(VendorStatus.Active)]
    [InlineData(VendorStatus.UnderReview)]
    public void Active_and_under_review_vendors_can_be_invited(VendorStatus status)
    {
        Assert.Null(RfqRules.VendorEligibilityError(status, allowInactive: false));
    }

    [Fact]
    public void An_rfq_needs_at_least_one_vendor_to_be_issued()
    {
        var today = new DateOnly(2026, 12, 3);

        var error = Assert.Throws<AppException>(
            () => RfqRules.EnsureCanIssue(0, today.AddDays(7), today));

        Assert.Equal(409, error.StatusCode);
        RfqRules.EnsureCanIssue(2, today.AddDays(7), today);
    }

    [Fact]
    public void Only_draft_rfqs_can_be_edited()
    {
        RfqRules.EnsureDraft(RfqStatus.Draft, "changed");

        Assert.Throws<AppException>(() => RfqRules.EnsureDraft(RfqStatus.Issued, "changed"));
        Assert.Throws<AppException>(() => RfqRules.EnsureDraft(RfqStatus.Closed, "changed"));
    }
}
