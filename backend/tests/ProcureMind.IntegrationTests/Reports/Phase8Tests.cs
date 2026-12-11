using System.Text.Json;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.IntegrationTests.Reports;

public class Phase8Tests : IClassFixture<Invoices.InvoiceWorkflowFixture>
{
    private readonly Invoices.InvoiceWorkflowFixture _fixture;

    public Phase8Tests(Invoices.InvoiceWorkflowFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Spending_report_total_matches_the_seeded_purchase_order()
    {
        var report = await _fixture.Reports.GetSpendingAsync(null, null, null);

        Assert.Single(report.Rows);
        Assert.Equal(1000m, report.TotalAmount);
        Assert.Equal(1000m, report.Rows[0].TotalAmount);
    }

    [Fact]
    public async Task Assistant_spending_ignores_invoices_for_purchase_orders_outside_the_window()
    {
        var response = await _fixture.Assistant.AskAsync("what is our spending");

        Assert.Equal("spending_summary", response.Tool);
        var payload = JsonSerializer.Serialize(response.Data);
        Assert.Contains("\"purchaseOrderCount\":1", payload);
        Assert.Contains("\"billedAmount\":2300", payload);
        // The old order's 500 payment must not be counted (that would be 2500).
        Assert.Contains("\"paidAmount\":2000", payload);
    }

    [Fact]
    public async Task Assistant_spending_reconciles_outstanding_against_billed_invoices()
    {
        var response = await _fixture.Assistant.AskAsync("what is our spending");

        Assert.Equal("spending_summary", response.Tool);
        var payload = JsonSerializer.Serialize(response.Data);
        Assert.Contains("\"totalAmount\":1000", payload);
        Assert.Contains("\"billedAmount\":2300", payload);
        Assert.Contains("\"paidAmount\":2000", payload);
        Assert.Contains("\"outstandingAmount\":300", payload);
        Assert.DoesNotContain("overpaid", response.Answer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Spending_report_and_export_reconcile_outstanding_against_billed_invoices()
    {
        var report = await _fixture.Reports.GetSpendingAsync(null, null, null);

        var row = Assert.Single(report.Rows);
        Assert.Equal(1000m, row.TotalAmount);
        Assert.Equal(2300m, row.BilledAmount);
        Assert.Equal(2000m, row.PaidAmount);
        Assert.Equal(300m, row.OutstandingAmount);
        Assert.Equal(2300m, report.TotalBilled);
        Assert.Equal(300m, report.TotalOutstanding);

        var (content, fileName, contentType) = await _fixture.Reports.ExportSpendingAsync(
            ReportExportFormat.Csv,
            null,
            null,
            null);
        var csv = System.Text.Encoding.UTF8.GetString(content);

        Assert.EndsWith(".csv", fileName);
        Assert.Equal("text/csv", contentType);
        Assert.Contains("Billed", csv);
        Assert.Contains("2300.00,1000.00,2000.00,300.00", csv);
    }

    [Fact]
    public async Task Assistant_handles_an_unsupported_question_safely()
    {
        var response = await _fixture.Assistant.AskAsync("tell me a joke");

        Assert.Equal("unsupported", response.Tool);
        Assert.False(string.IsNullOrWhiteSpace(response.Answer));
    }

    [Fact]
    public async Task Assistant_returns_invoice_status_counts()
    {
        var response = await _fixture.Assistant.AskAsync("invoice status");

        Assert.Equal("invoice_status", response.Tool);
        Assert.NotNull(response.Data);
    }

    [Fact]
    public async Task Assistant_shows_a_requester_only_their_own_spending()
    {
        var otherRequester = _fixture.AssistantAs(Guid.NewGuid(), RoleNames.Requester);

        var response = await otherRequester.AskAsync("what is our spending");

        Assert.Equal("spending_summary", response.Tool);
        var payload = JsonSerializer.Serialize(response.Data);
        Assert.Contains("\"totalAmount\":0", payload);
        Assert.Contains("\"scoped\":true", payload);
    }

    [Fact]
    public async Task Assistant_lets_a_requester_see_spending_for_their_own_request()
    {
        var owner = _fixture.AssistantAs(_fixture.AdminUserId, RoleNames.Requester);

        var response = await owner.AskAsync("what is our spending");

        Assert.Equal("spending_summary", response.Tool);
        var payload = JsonSerializer.Serialize(response.Data);
        Assert.Contains("\"totalAmount\":1000", payload);
        Assert.Contains("\"scoped\":true", payload);
    }

    [Fact]
    public async Task Assistant_filters_invoice_counts_for_a_requester_without_records()
    {
        var otherRequester = _fixture.AssistantAs(Guid.NewGuid(), RoleNames.Requester);

        var response = await otherRequester.AskAsync("invoice status");

        Assert.Equal("invoice_status", response.Tool);
        Assert.Equal("[]", JsonSerializer.Serialize(response.Data));
    }

    [Fact]
    public async Task Assistant_spending_covers_all_records_for_finance()
    {
        var finance = _fixture.AssistantAs(Guid.NewGuid(), RoleNames.FinanceOfficer);

        var response = await finance.AskAsync("what is our spending");

        Assert.Equal("spending_summary", response.Tool);
        var payload = JsonSerializer.Serialize(response.Data);
        Assert.Contains("\"totalAmount\":1000", payload);
        Assert.DoesNotContain("\"scoped\":true", payload);
    }
}
