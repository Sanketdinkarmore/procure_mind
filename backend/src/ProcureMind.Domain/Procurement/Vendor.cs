using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class Vendor : EntityBase
{
    public string VendorCode { get; set; } = string.Empty;

    public string LegalName { get; set; } = string.Empty;

    public string ContactPerson { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Address { get; set; }

    public string Country { get; set; } = string.Empty;

    public string? TaxIdentifier { get; set; }

    public string? PaymentTerms { get; set; }

    public string? Category { get; set; }

    public VendorStatus Status { get; set; } = VendorStatus.Active;

    public string? Notes { get; set; }

    public Guid? CreatedByUserId { get; set; }
}
