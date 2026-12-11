using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ProcureMind.Infrastructure.Procurement;

public sealed class ReportsService : IReportsService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public ReportsService(ProcureMindDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    private static DateOnly DefaultFrom(DateOnly? from) =>
        from ?? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-12));

    private static DateOnly DefaultTo(DateOnly? to) =>
        to ?? DateOnly.FromDateTime(DateTime.UtcNow);

    private IQueryable<PurchaseOrder> PurchaseOrders(DateOnly from, DateOnly to, Guid? vendorId)
    {
        var query = _dbContext.PurchaseOrders.AsNoTracking()
            .Where(entity => entity.IssueDate >= from && entity.IssueDate <= to);

        if (vendorId is { } id)
        {
            query = query.Where(entity => entity.VendorId == id);
        }

        return query;
    }

    public async Task<SpendingReportDto> GetSpendingAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default)
    {
        var startDate = DefaultFrom(from);
        var endDate = DefaultTo(to);

        var orders = await PurchaseOrders(startDate, endDate, vendorId).ToListAsync(cancellationToken);

        var orderIds = orders.Select(order => order.Id).ToList();
        var invoices = await _dbContext.Invoices.AsNoTracking()
            .Include(invoice => invoice.Payments)
            .Where(invoice => invoice.PurchaseOrderId != null && orderIds.Contains(invoice.PurchaseOrderId.Value))
            .ToListAsync(cancellationToken);

        // Outstanding reconciles against invoices actually billed, the same definition the
        // assistant uses, so extra invoices for one order never read as an overpayment.
        var billedInvoices = invoices
            .Where(invoice => !invoice.IsDuplicate
                && invoice.Status is not InvoiceStatus.Rejected and not InvoiceStatus.Cancelled)
            .ToList();

        var vendorIds = orders.Select(order => order.VendorId).Distinct().ToList();
        var vendorNames = await _dbContext.Vendors.AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var rows = orders
            .GroupBy(order => new { Month = order.IssueDate.ToString("yyyy-MM"), order.VendorId })
            .Select(group =>
            {
                var groupOrderIds = group.Select(order => order.Id).ToHashSet();
                var groupInvoices = billedInvoices
                    .Where(invoice => invoice.PurchaseOrderId is { } id && groupOrderIds.Contains(id))
                    .ToList();
                var ordered = group.Sum(order => order.GrandTotal);
                var billed = groupInvoices.Sum(invoice => invoice.GrandTotal);
                var paid = groupInvoices.Sum(invoice => invoice.Payments.Sum(payment => payment.Amount));

                return new SpendingReportRowDto(
                    group.Key.VendorId,
                    vendorNames.GetValueOrDefault(group.Key.VendorId, group.Key.VendorId.ToString()),
                    group.Key.Month,
                    group.Count(),
                    groupInvoices.Count,
                    billed,
                    ordered,
                    paid,
                    billed - paid);
            })
            .OrderBy(row => row.Month)
            .ThenBy(row => row.VendorName)
            .ToList();

        return new SpendingReportDto(
            rows,
            rows.Sum(row => row.TotalAmount),
            rows.Sum(row => row.BilledAmount),
            rows.Sum(row => row.PaidAmount),
            rows.Sum(row => row.OutstandingAmount));
    }

    public async Task<VendorPerformanceReportDto> GetVendorPerformanceAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default)
    {
        var startDate = DefaultFrom(from);
        var endDate = DefaultTo(to);

        var orders = await PurchaseOrders(startDate, endDate, null)
            .Include(order => order.Receipts)
            .ToListAsync(cancellationToken);
        var orderIds = orders.Select(order => order.Id).ToList();
        var invoices = await _dbContext.Invoices.AsNoTracking()
            .Include(invoice => invoice.MatchingResults).ThenInclude(result => result.Discrepancies)
            .Where(invoice => invoice.PurchaseOrderId != null && orderIds.Contains(invoice.PurchaseOrderId.Value))
            .ToListAsync(cancellationToken);

        var vendorIds = orders.Select(order => order.VendorId).Distinct().ToList();
        var vendors = await _dbContext.Vendors.AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var rows = orders
            .GroupBy(order => order.VendorId)
            .Select(group =>
            {
                var groupOrders = group.ToList();
                var groupOrderIds = groupOrders.Select(order => order.Id).ToHashSet();
                var groupInvoices = invoices
                    .Where(invoice => invoice.PurchaseOrderId.HasValue && groupOrderIds.Contains(invoice.PurchaseOrderId.Value))
                    .ToList();
                var receiptCount = groupOrders.Sum(order => order.Receipts.Count);
                var onTimeCount = groupOrders.Sum(order =>
                    order.Receipts.Count(receipt =>
                        receipt.ReceivedDate <= order.IssueDate.AddDays(30)));
                var variances = groupInvoices
                    .Where(invoice =>
                        groupOrders.Any(order => order.Id == invoice.PurchaseOrderId && order.GrandTotal > 0))
                    .Select(invoice =>
                    {
                        var order = groupOrders.First(candidate => candidate.Id == invoice.PurchaseOrderId);
                        return Math.Abs((invoice.GrandTotal - order.GrandTotal) / order.GrandTotal) * 100m;
                    })
                    .ToList();

                return new VendorPerformanceRowDto(
                    group.Key,
                    vendors.TryGetValue(group.Key, out var vendorName) ? vendorName : group.Key.ToString(),
                    groupOrders.Count,
                    receiptCount,
                    receiptCount == 0 ? 0m : Math.Round((decimal)onTimeCount / receiptCount * 100m, 2),
                    variances.Count == 0 ? 0m : Math.Round(variances.Average(), 2),
                    groupInvoices.Sum(invoice => invoice.MatchingResults.Sum(result => result.Discrepancies.Count)),
                    groupInvoices.Count(invoice => invoice.MatchingResults.Any(result => result.Status == InvoiceMatchingStatus.Matched)),
                    groupInvoices.Count);
            })
            .OrderBy(row => row.VendorName)
            .ToList();

        return new VendorPerformanceReportDto(rows);
    }

    public async Task<DiscrepancyReportDto> GetDiscrepanciesAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default)
    {
        var startDate = DefaultFrom(from);
        var endDate = DefaultTo(to);

        var invoices = await _dbContext.Invoices.AsNoTracking()
            .Include(invoice => invoice.MatchingResults).ThenInclude(result => result.Discrepancies)
            .Where(invoice => invoice.InvoiceDate >= startDate && invoice.InvoiceDate <= endDate)
            .ToListAsync(cancellationToken);

        if (vendorId is { } id)
        {
            invoices = invoices.Where(invoice => invoice.VendorId == id).ToList();
        }

        var vendorIds = invoices.Select(invoice => invoice.VendorId).Distinct().ToList();
        var vendors = await _dbContext.Vendors.AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var rows = invoices
            .SelectMany(invoice => invoice.MatchingResults.SelectMany(result =>
                result.Discrepancies.Select(discrepancy => new
                {
                    invoice,
                    discrepancy,
                    result.CalculatedAtUtc
                })))
            .GroupBy(item => new
            {
                item.invoice.Id,
                item.invoice.InvoiceNumber,
                item.invoice.VendorId,
                Type = item.discrepancy.Type.ToString(),
                Severity = item.discrepancy.Severity.ToString()
            })
            .Select(group => new DiscrepancyReportRowDto(
                group.Key.Id,
                group.Key.InvoiceNumber,
                vendors.TryGetValue(group.Key.VendorId, out var name) ? name : group.Key.VendorId.ToString(),
                group.Key.Type,
                group.Key.Severity,
                group.Count(),
                group.Count(item => item.discrepancy.IsResolved),
                group.Max(item => item.CalculatedAtUtc)))
            .OrderByDescending(row => row.CreatedAtUtc)
            .ToList();

        return new DiscrepancyReportDto(
            rows,
            rows.Sum(row => row.Count),
            rows.Sum(row => row.ResolvedCount));
    }

    public async Task<VendorScorecardTrendsDto> GetVendorScorecardTrendsAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default)
    {
        var startDate = DefaultFrom(from);
        var endDate = DefaultTo(to);

        var orders = await PurchaseOrders(startDate, endDate, vendorId)
            .Include(order => order.Receipts)
            .ToListAsync(cancellationToken);

        var orderIds = orders.Select(order => order.Id).ToList();
        var invoices = await _dbContext.Invoices.AsNoTracking()
            .Include(invoice => invoice.MatchingResults).ThenInclude(result => result.Discrepancies)
            .Where(invoice => invoice.PurchaseOrderId != null && orderIds.Contains(invoice.PurchaseOrderId.Value))
            .ToListAsync(cancellationToken);

        var trendVendorIds = orders.Select(order => order.VendorId).Distinct().ToList();
        var vendors = await _dbContext.Vendors.AsNoTracking()
            .Where(vendor => trendVendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var rows = orders
            .GroupBy(order => new { order.VendorId, Month = order.IssueDate.ToString("yyyy-MM") })
            .Select(group =>
            {
                var monthOrders = group.ToList();
                var monthOrderIds = monthOrders.Select(order => order.Id).ToHashSet();
                var monthInvoices = invoices
                    .Where(invoice => invoice.PurchaseOrderId is { } id && monthOrderIds.Contains(id))
                    .ToList();

                var receiptCount = monthOrders.Sum(order => order.Receipts.Count);
                var onTimeCount = monthOrders.Sum(order =>
                    order.Receipts.Count(receipt => receipt.ReceivedDate <= order.IssueDate.AddDays(30)));

                var variances = monthInvoices
                    .Where(invoice => monthOrders.Any(order =>
                        order.Id == invoice.PurchaseOrderId && order.GrandTotal > 0))
                    .Select(invoice =>
                    {
                        var order = monthOrders.First(candidate => candidate.Id == invoice.PurchaseOrderId);
                        return Math.Abs((invoice.GrandTotal - order.GrandTotal) / order.GrandTotal) * 100m;
                    })
                    .ToList();

                return new VendorScorecardTrendRowDto(
                    group.Key.VendorId,
                    vendors.GetValueOrDefault(group.Key.VendorId, group.Key.VendorId.ToString()),
                    group.Key.Month,
                    monthOrders.Count,
                    receiptCount,
                    receiptCount == 0 ? 0m : Math.Round((decimal)onTimeCount / receiptCount * 100m, 2),
                    variances.Count == 0 ? 0m : Math.Round(variances.Average(), 2),
                    monthInvoices.Sum(invoice =>
                        invoice.MatchingResults.Sum(result => result.Discrepancies.Count)));
            })
            .OrderBy(row => row.VendorName)
            .ThenBy(row => row.Month)
            .ToList();

        return new VendorScorecardTrendsDto(rows);
    }

    public Task<(byte[] Content, string FileName, string ContentType)> ExportVendorScorecardTrendsAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default) =>
        ExportAsync(
            "Vendor scorecard trends",
            format,
            async () =>
            {
                var report = await GetVendorScorecardTrendsAsync(from, to, vendorId, cancellationToken);
                var lines = new List<string[]>
                {
                    new[] { "Vendor", "Month", "PO count", "Receipts", "On-time %", "Avg variance %", "Discrepancies" }
                };
                lines.AddRange(report.Rows.Select(row => new[]
                {
                    row.VendorName,
                    row.Month,
                    row.PurchaseOrderCount.ToString(),
                    row.ReceiptCount.ToString(),
                    row.OnTimeReceiptRate.ToString("0.00"),
                    row.AverageInvoiceVariancePercent.ToString("0.00"),
                    row.DiscrepancyCount.ToString()
                }));
                return lines;
            },
            $"vendor-scorecard-trends-{DateTime.UtcNow:yyyyMMddHHmmss}",
            cancellationToken);

    public Task<(byte[] Content, string FileName, string ContentType)> ExportSpendingAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default) =>
        ExportAsync(
            "Spending report",
            format,
            async () =>
            {
                var report = await GetSpendingAsync(from, to, vendorId, cancellationToken);
                var lines = new List<string[]>
                {
                    new[] { "Month", "Vendor", "PO count", "Invoice count", "Billed", "Ordered", "Paid", "Outstanding" }
                };
                lines.AddRange(report.Rows.Select(row => new[]
                {
                    row.Month,
                    row.VendorName,
                    row.PurchaseOrderCount.ToString(),
                    row.InvoiceCount.ToString(),
                    row.BilledAmount.ToString("0.00"),
                    row.TotalAmount.ToString("0.00"),
                    row.PaidAmount.ToString("0.00"),
                    row.OutstandingAmount.ToString("0.00")
                }));
                lines.Add(new[]
                {
                    "Total", "", "", "",
                    report.TotalBilled.ToString("0.00"),
                    report.TotalAmount.ToString("0.00"),
                    report.TotalPaid.ToString("0.00"),
                    report.TotalOutstanding.ToString("0.00")
                });
                return lines;
            },
            $"spending-report-{DateTime.UtcNow:yyyyMMddHHmmss}",
            cancellationToken);

    public Task<(byte[] Content, string FileName, string ContentType)> ExportVendorPerformanceAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default) =>
        ExportAsync(
            "Vendor performance report",
            format,
            async () =>
            {
                var report = await GetVendorPerformanceAsync(from, to, cancellationToken);
                var lines = new List<string[]>
                {
                    new[] { "Vendor", "PO count", "Receipts", "On-time %", "Avg variance %", "Discrepancies", "Matched invoices", "Invoices" }
                };
                lines.AddRange(report.Rows.Select(row => new[]
                {
                    row.VendorName,
                    row.PurchaseOrderCount.ToString(),
                    row.ReceiptCount.ToString(),
                    row.OnTimeReceiptRate.ToString("0.00"),
                    row.AverageInvoiceVariancePercent.ToString("0.00"),
                    row.DiscrepancyCount.ToString(),
                    row.MatchedInvoiceCount.ToString(),
                    row.InvoiceCount.ToString()
                }));
                return lines;
            },
            $"vendor-performance-report-{DateTime.UtcNow:yyyyMMddHHmmss}",
            cancellationToken);

    public Task<(byte[] Content, string FileName, string ContentType)> ExportDiscrepanciesAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default) =>
        ExportAsync(
            "Discrepancy report",
            format,
            async () =>
            {
                var report = await GetDiscrepanciesAsync(from, to, vendorId, cancellationToken);
                var lines = new List<string[]>
                {
                    new[] { "Invoice", "Vendor", "Type", "Severity", "Count", "Resolved", "Calculated at" }
                };
                lines.AddRange(report.Rows.Select(row => new[]
                {
                    row.InvoiceNumber,
                    row.VendorName,
                    row.Type,
                    row.Severity,
                    row.Count.ToString(),
                    row.ResolvedCount.ToString(),
                    row.CreatedAtUtc.ToString("u")
                }));
                lines.Add(new[] { "Total", "", "", "", report.TotalCount.ToString(), report.TotalResolved.ToString(), "" });
                return lines;
            },
            $"discrepancy-report-{DateTime.UtcNow:yyyyMMddHHmmss}",
            cancellationToken);

    private async Task<(byte[] Content, string FileName, string ContentType)> ExportAsync(
        string title,
        ReportExportFormat format,
        Func<Task<List<string[]>>> rowsFactory,
        string baseFileName,
        CancellationToken cancellationToken)
    {
        var rows = await rowsFactory();

        if (format == ReportExportFormat.Csv)
        {
            var builder = new System.Text.StringBuilder();
            foreach (var row in rows)
            {
                builder.AppendLine(string.Join(",", row.Select(EscapeCsv)));
            }

            return (
                System.Text.Encoding.UTF8.GetBytes(builder.ToString()),
                baseFileName + ".csv",
                "text/csv");
        }

        QuestPDF.Settings.License = LicenseType.Community;
        var document = QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Header().Text(title).FontSize(16).Bold();
                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        foreach (var _ in rows[0])
                        {
                            columns.RelativeColumn();
                        }
                    });
                    table.Header(header =>
                    {
                        foreach (var cell in rows[0])
                        {
                            header.Cell().Text(cell).Bold();
                        }
                    });
                    foreach (var row in rows.Skip(1))
                    {
                        foreach (var cell in row)
                        {
                            table.Cell().Text(cell);
                        }
                    }
                });
            });
        });

        return (
            document.GeneratePdf(),
            baseFileName + ".pdf",
            "application/pdf");
    }

    private static string EscapeCsv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
