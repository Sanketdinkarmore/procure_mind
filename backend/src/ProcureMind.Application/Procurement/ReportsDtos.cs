using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record ReportDateRange(DateOnly? From, DateOnly? To);

public record SpendingReportRowDto(
    Guid? VendorId,
    string VendorName,
    string Month,
    int PurchaseOrderCount,
    int InvoiceCount,
    decimal BilledAmount,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount);

public record SpendingReportDto(
    IReadOnlyList<SpendingReportRowDto> Rows,
    decimal TotalAmount,
    decimal TotalBilled,
    decimal TotalPaid,
    decimal TotalOutstanding);

public record VendorPerformanceRowDto(
    Guid VendorId,
    string VendorName,
    int PurchaseOrderCount,
    int ReceiptCount,
    decimal OnTimeReceiptRate,
    decimal AverageInvoiceVariancePercent,
    int DiscrepancyCount,
    int MatchedInvoiceCount,
    int InvoiceCount);

public record VendorPerformanceReportDto(IReadOnlyList<VendorPerformanceRowDto> Rows);

/// <summary>One vendor's month-by-month delivery and billing behaviour.</summary>
public record VendorScorecardTrendRowDto(
    Guid VendorId,
    string VendorName,
    string Month,
    int PurchaseOrderCount,
    int ReceiptCount,
    decimal OnTimeReceiptRate,
    decimal AverageInvoiceVariancePercent,
    int DiscrepancyCount);

public record VendorScorecardTrendsDto(IReadOnlyList<VendorScorecardTrendRowDto> Rows);

public record DiscrepancyReportRowDto(
    Guid InvoiceId,
    string InvoiceNumber,
    string VendorName,
    string Type,
    string Severity,
    int Count,
    int ResolvedCount,
    DateTime CreatedAtUtc);

public record DiscrepancyReportDto(
    IReadOnlyList<DiscrepancyReportRowDto> Rows,
    int TotalCount,
    int TotalResolved);

public enum ReportExportFormat
{
    Csv,
    Pdf
}

public interface IReportsService
{
    Task<SpendingReportDto> GetSpendingAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default);

    Task<VendorPerformanceReportDto> GetVendorPerformanceAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default);

    Task<DiscrepancyReportDto> GetDiscrepanciesAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName, string ContentType)> ExportSpendingAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName, string ContentType)> ExportVendorPerformanceAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName, string ContentType)> ExportDiscrepanciesAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default);

    Task<VendorScorecardTrendsDto> GetVendorScorecardTrendsAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName, string ContentType)> ExportVendorScorecardTrendsAsync(
        ReportExportFormat format,
        DateOnly? from,
        DateOnly? to,
        Guid? vendorId,
        CancellationToken cancellationToken = default);
}