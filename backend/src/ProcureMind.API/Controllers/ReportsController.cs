using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.ProcurementOfficer},{RoleNames.FinanceOfficer},{RoleNames.DepartmentManager}")]
public class ReportsController : ControllerBase
{
    private readonly IReportsService _reports;

    public ReportsController(IReportsService reports)
    {
        _reports = reports;
    }

    [HttpGet("spending")]
    public async Task<ActionResult<SpendingReportDto>> Spending(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken) =>
        Ok(await _reports.GetSpendingAsync(from, to, vendorId, cancellationToken));

    [HttpGet("vendors/performance")]
    public async Task<ActionResult<VendorPerformanceReportDto>> VendorPerformance(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken) =>
        Ok(await _reports.GetVendorPerformanceAsync(from, to, cancellationToken));

    [HttpGet("vendors/scorecard-trends")]
    public async Task<ActionResult<VendorScorecardTrendsDto>> VendorScorecardTrends(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken) =>
        Ok(await _reports.GetVendorScorecardTrendsAsync(from, to, vendorId, cancellationToken));

    [HttpGet("vendors/scorecard-trends/export")]
    public async Task<IActionResult> ExportVendorScorecardTrends(
        [FromQuery] string format,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken)
    {
        var parsed = ParseFormat(format);
        var result = await _reports.ExportVendorScorecardTrendsAsync(
            parsed, from, to, vendorId, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("discrepancies")]
    public async Task<ActionResult<DiscrepancyReportDto>> Discrepancies(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken) =>
        Ok(await _reports.GetDiscrepanciesAsync(from, to, vendorId, cancellationToken));

    [HttpGet("spending/export")]
    public async Task<IActionResult> ExportSpending(
        [FromQuery] string format,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken)
    {
        var parsed = ParseFormat(format);
        var result = await _reports.ExportSpendingAsync(parsed, from, to, vendorId, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("vendors/performance/export")]
    public async Task<IActionResult> ExportVendorPerformance(
        [FromQuery] string format,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var parsed = ParseFormat(format);
        var result = await _reports.ExportVendorPerformanceAsync(parsed, from, to, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpGet("discrepancies/export")]
    public async Task<IActionResult> ExportDiscrepancies(
        [FromQuery] string format,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? vendorId,
        CancellationToken cancellationToken)
    {
        var parsed = ParseFormat(format);
        var result = await _reports.ExportDiscrepanciesAsync(parsed, from, to, vendorId, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    private static ReportExportFormat ParseFormat(string format) =>
        string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase)
            ? ReportExportFormat.Pdf
            : ReportExportFormat.Csv;
}