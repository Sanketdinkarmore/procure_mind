using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A supporting file (quote, specification, delivery note, photo) stored against another
/// procurement document. One table serves every owner type so upload rules stay identical.
/// </summary>
public class EntityAttachment : EntityBase
{
    /// <summary>Wire name of the owning aggregate, for example PURCHASE_REQUEST.</summary>
    public string OwnerType { get; set; } = string.Empty;

    public Guid OwnerId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";

    public long FileSize { get; set; }

    public string? Sha256Hash { get; set; }

    public string? Description { get; set; }

    public Guid UploadedByUserId { get; set; }

    public string UploadedByName { get; set; } = string.Empty;
}
