using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.IntegrationTests.Invoices;

/// <summary>
/// Phase 7 acceptance rules exercised through the real service and database:
/// duplicate invoices, unresolved discrepancies, payment caps and partial payments.
/// </summary>
public class InvoiceWorkflowTests : IClassFixture<InvoiceWorkflowFixture>
{
    private readonly InvoiceWorkflowFixture _fixture;

    public InvoiceWorkflowTests(InvoiceWorkflowFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task A_duplicate_invoice_number_for_the_same_vendor_is_rejected()
    {
        var number = _fixture.NewInvoiceNumber();
        var first = await _fixture.UploadAsync(number);
        Assert.Equal(InvoiceStatus.Uploaded, first.Status);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => _fixture.UploadAsync(number));

        Assert.Equal(409, exception.StatusCode);
        Assert.Contains("already exists", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unresolved_discrepancies_block_approval_until_they_are_resolved()
    {
        var invoice = await _fixture.UploadAsync(_fixture.NewInvoiceNumber());
        var corrected = await _fixture.SetSingleLineAsync(invoice.Id, quantity: 12m, unitPrice: 100m);
        Assert.Equal(InvoiceStatus.NeedsReview, corrected.Status);

        var matched = await _fixture.Invoices.MatchAsync(invoice.Id);
        Assert.Equal(InvoiceStatus.Discrepancy, matched.Status);

        var discrepancy = Assert.Single(matched.MatchingResults);
        Assert.Equal(InvoiceMatchingStatus.Discrepancy, discrepancy.Status);
        Assert.NotEmpty(discrepancy.Discrepancies);
        Assert.Contains(
            discrepancy.Discrepancies,
            item => item.Type == InvoiceDiscrepancyType.Quantity);

        var blocked = await Assert.ThrowsAsync<AppException>(
            () => _fixture.Invoices.ApproveAsync(
                invoice.Id,
                new ApproveInvoiceRequest("Trying to approve too early.")));
        Assert.Equal(409, blocked.StatusCode);
        Assert.Contains("discrepanc", blocked.Message, StringComparison.OrdinalIgnoreCase);

        foreach (var item in discrepancy.Discrepancies)
        {
            var resolved = await _fixture.Invoices.ResolveDiscrepancyAsync(
                invoice.Id,
                item.Id,
                new ResolveInvoiceDiscrepancyRequest(
                    "Vendor credit note issued; exception accepted."));
            var refreshed = resolved.MatchingResults[0].Discrepancies
                .Single(candidate => candidate.Id == item.Id);
            Assert.True(refreshed.IsResolved);
            Assert.Equal(
                "Vendor credit note issued; exception accepted.",
                refreshed.ResolutionReason);
        }

        var approved = await _fixture.Invoices.ApproveAsync(
            invoice.Id,
            new ApproveInvoiceRequest("Documented exception approved."));
        Assert.Equal(InvoiceStatus.ApprovedForPayment, approved.Status);
        Assert.NotNull(approved.ApprovedAtUtc);
    }

    [Fact]
    public async Task A_resolved_discrepancy_requires_a_reason()
    {
        var invoice = await _fixture.UploadAsync(_fixture.NewInvoiceNumber());
        await _fixture.SetSingleLineAsync(invoice.Id, quantity: 11m, unitPrice: 100m);
        var matched = await _fixture.Invoices.MatchAsync(invoice.Id);
        var discrepancy = matched.MatchingResults[0].Discrepancies[0];

        var exception = await Assert.ThrowsAsync<AppException>(
            () => _fixture.Invoices.ResolveDiscrepancyAsync(
                invoice.Id,
                discrepancy.Id,
                new ResolveInvoiceDiscrepancyRequest("   ")));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task Payments_accumulate_from_partial_to_paid_and_cannot_exceed_the_total()
    {
        var invoice = await _fixture.UploadAsync(_fixture.NewInvoiceNumber());
        var corrected = await _fixture.SetSingleLineAsync(invoice.Id, quantity: 10m, unitPrice: 100m);
        Assert.True(
            corrected.Items.Count == 1,
            $"Expected one invoice line but found {corrected.Items.Count}: "
                + string.Join("; ", corrected.Items.Select(
                    item => $"{item.Description} x{item.Quantity} @{item.UnitPrice}")));
        var matched = await _fixture.Invoices.MatchAsync(invoice.Id);
        Assert.True(
            matched.Status == InvoiceStatus.Matched,
            "Unexpected discrepancies: " + string.Join(
                "; ",
                matched.MatchingResults[0].Discrepancies.Select(
                    discrepancy => $"{discrepancy.Type}: {discrepancy.ExpectedValue} vs "
                        + $"{discrepancy.ActualValue} — {discrepancy.Explanation}")));

        var approved = await _fixture.Invoices.ApproveAsync(
            invoice.Id,
            new ApproveInvoiceRequest("Clean three-way match."));
        Assert.Equal(InvoiceStatus.ApprovedForPayment, approved.Status);

        var first = await _fixture.Invoices.RecordPaymentAsync(
            invoice.Id,
            new RecordInvoicePaymentRequest("UTR-PART-1", null, 600m, "BankTransfer"));
        Assert.Equal(InvoiceStatus.PartiallyPaid, first.Status);
        Assert.Equal(600m, first.PaidTotal);
        Assert.Equal(400m, first.RemainingAmount);

        var over = await Assert.ThrowsAsync<AppException>(
            () => _fixture.Invoices.RecordPaymentAsync(
                invoice.Id,
                new RecordInvoicePaymentRequest("UTR-OVER", null, 500m, "BankTransfer")));
        Assert.Equal(400, over.StatusCode);
        Assert.Contains("remaining", over.Message, StringComparison.OrdinalIgnoreCase);

        var second = await _fixture.Invoices.RecordPaymentAsync(
            invoice.Id,
            new RecordInvoicePaymentRequest("UTR-PART-2", null, 400m, "BankTransfer"));
        Assert.Equal(InvoiceStatus.Paid, second.Status);
        Assert.Equal(1000m, second.PaidTotal);
        Assert.Equal(0m, second.RemainingAmount);
        Assert.Equal(2, second.Payments.Count);

        var afterPaid = await Assert.ThrowsAsync<AppException>(
            () => _fixture.Invoices.RecordPaymentAsync(
                invoice.Id,
                new RecordInvoicePaymentRequest("UTR-AFTER", null, 1m, "BankTransfer")));
        Assert.Equal(409, afterPaid.StatusCode);
    }

    [Fact]
    public async Task Payment_is_not_allowed_before_finance_approval()
    {
        var invoice = await _fixture.UploadAsync(_fixture.NewInvoiceNumber());
        await _fixture.SetSingleLineAsync(invoice.Id, quantity: 10m, unitPrice: 100m);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => _fixture.Invoices.RecordPaymentAsync(
                invoice.Id,
                new RecordInvoicePaymentRequest("UTR-EARLY", null, 100m, "BankTransfer")));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task Approval_is_refused_when_no_matching_run_exists()
    {
        var invoice = await _fixture.UploadAsync(_fixture.NewInvoiceNumber());
        await _fixture.SetSingleLineAsync(invoice.Id, quantity: 10m, unitPrice: 100m);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => _fixture.Invoices.ApproveAsync(
                invoice.Id,
                new ApproveInvoiceRequest("No matching run.")));

        Assert.Equal(400, exception.StatusCode);
        Assert.Contains("matching", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}
