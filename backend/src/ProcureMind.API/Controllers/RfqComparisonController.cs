using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/rfqs/{rfqId:guid}")]
[Authorize]
public class RfqComparisonController : ControllerBase
{
    private const string WriteRoles = $"{RoleNames.Admin},{RoleNames.ProcurementOfficer}";

    private readonly IQuotationComparisonService _comparisonService;

    public RfqComparisonController(IQuotationComparisonService comparisonService)
    {
        _comparisonService = comparisonService;
    }

    [HttpGet("comparison")]
    public async Task<ActionResult<RfqComparisonDto>> GetComparison(
        Guid rfqId,
        CancellationToken cancellationToken)
    {
        return Ok(await _comparisonService.GetComparisonAsync(rfqId, cancellationToken));
    }

    [HttpPost("comparison/recommendation")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<AiRecommendationDto>> RequestRecommendation(
        Guid rfqId,
        CancellationToken cancellationToken)
    {
        var recommendation = await _comparisonService.RequestRecommendationAsync(rfqId, cancellationToken);
        return Accepted(recommendation);
    }

    [HttpPost("select-vendor")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<VendorSelectionDto>> SelectVendor(
        Guid rfqId,
        [FromBody] SelectVendorRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _comparisonService.SelectVendorAsync(rfqId, request, cancellationToken));
    }

    [HttpGet("selections")]
    public async Task<ActionResult<IReadOnlyList<VendorSelectionDto>>> GetSelections(
        Guid rfqId,
        CancellationToken cancellationToken)
    {
        return Ok(await _comparisonService.GetSelectionsAsync(rfqId, cancellationToken));
    }
}
