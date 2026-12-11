using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class RfqDocument : EntityBase
{
    public Guid RfqId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/pdf";

    public long FileSize { get; set; }

    public string? Sha256Hash { get; set; }
}
