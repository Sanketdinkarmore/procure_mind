using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// The spending limit a department is given for one fiscal year and currency.
/// Encumbrance is derived from live purchase orders and paid invoices, never stored here,
/// so a budget can never drift away from the documents that consumed it.
/// </summary>
public class DepartmentBudget : EntityBase
{
    public Guid DepartmentId { get; set; }

    public int FiscalYear { get; set; }

    public string CurrencyCode { get; set; } = "INR";

    public decimal Amount { get; set; }

    public string? Notes { get; set; }

    public Guid? CreatedByUserId { get; set; }
}
