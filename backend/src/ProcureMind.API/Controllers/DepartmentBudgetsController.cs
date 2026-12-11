using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;

namespace ProcureMind.API.Controllers;

[ApiController]
[Route("api/v1/department-budgets")]
[Authorize]
public class DepartmentBudgetsController : ControllerBase
{
    private readonly IDepartmentBudgetService _budgets;

    public DepartmentBudgetsController(IDepartmentBudgetService budgets)
    {
        _budgets = budgets;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DepartmentBudgetDto>>> GetAll(
        [FromQuery] int? fiscalYear,
        CancellationToken cancellationToken) =>
        Ok(await _budgets.GetBudgetsAsync(fiscalYear, cancellationToken));

    [HttpGet("positions")]
    public async Task<ActionResult<IReadOnlyList<BudgetPositionDto>>> Positions(
        [FromQuery] int? fiscalYear,
        CancellationToken cancellationToken) =>
        Ok(await _budgets.GetPositionsAsync(
            fiscalYear ?? DateTime.UtcNow.Year,
            cancellationToken));

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<DepartmentBudgetDto>> Create(
        [FromBody] CreateDepartmentBudgetRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _budgets.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetAll), new { fiscalYear = created.FiscalYear }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<ActionResult<DepartmentBudgetDto>> Update(
        Guid id,
        [FromBody] UpdateDepartmentBudgetRequest request,
        CancellationToken cancellationToken) =>
        Ok(await _budgets.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _budgets.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
