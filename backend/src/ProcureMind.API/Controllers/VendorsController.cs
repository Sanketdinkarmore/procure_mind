using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/vendors")]
[Authorize]
public class VendorsController : ControllerBase
{
    private const string WriteRoles = $"{RoleNames.Admin},{RoleNames.ProcurementOfficer}";

    private readonly IVendorService _vendorService;

    public VendorsController(IVendorService vendorService)
    {
        _vendorService = vendorService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<VendorSummaryDto>>> GetAll(
        [FromQuery] VendorListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await _vendorService.GetPagedAsync(query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VendorDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _vendorService.GetByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<VendorDto>> Create(
        [FromBody] CreateVendorRequest request,
        CancellationToken cancellationToken)
    {
        var vendor = await _vendorService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = vendor.Id }, vendor);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<VendorDto>> Update(
        Guid id,
        [FromBody] UpdateVendorRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _vendorService.UpdateAsync(id, request, cancellationToken));
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = WriteRoles)]
    public async Task<ActionResult<VendorDto>> ChangeStatus(
        Guid id,
        [FromBody] ChangeVendorStatusRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _vendorService.ChangeStatusAsync(id, request, cancellationToken));
    }
}
