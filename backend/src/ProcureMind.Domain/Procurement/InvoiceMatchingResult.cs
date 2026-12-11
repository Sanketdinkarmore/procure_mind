using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A deterministic three-way matching run. Every run is kept so finance can see how
/// the result changed after corrections.
/// </summary>
public class InvoiceMatchingResult : EntityBase
{
    public Guid InvoiceId { get; set; }

    public Guid? PurchaseOrderId { get; set; }

    public InvoiceMatchingStatus Status { get; set; }

    public string SummaryJson { get; set; } = "{}";

    public decimal ExpectedSubtotal { get; set; }

    public decimal ExpectedTaxTotal { get; set; }

    public decimal ExpectedGrandTotal { get; set; }

    public DateTime CalculatedAtUtc { get; set; } = DateTime.UtcNow;

    public Guid CalculatedByUserId { get; set; }

    public List<InvoiceMatchingDiscrepancy> Discrepancies { get; set; } = [];
}

public class InvoiceMatchingDiscrepancy : EntityBase
{
    public Guid MatchingResultId { get; set; }

    public InvoiceDiscrepancyType Type { get; set; }

    public string ExpectedValue { get; set; } = string.Empty;

    public string ActualValue { get; set; } = string.Empty;

    public InvoiceDiscrepancySeverity Severity { get; set; }

    public string Explanation { get; set; } = string.Empty;

    public bool IsResolved { get; set; }

    public Guid? ResolvedByUserId { get; set; }

    public string? ResolutionReason { get; set; }

    public DateTime? ResolvedAtUtc { get; set; }
}
