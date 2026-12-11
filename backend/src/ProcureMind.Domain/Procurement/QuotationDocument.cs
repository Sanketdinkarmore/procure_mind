using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class QuotationDocument : EntityBase
{
    public Guid QuotationId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/pdf";

    public long FileSize { get; set; }

    public string? Sha256Hash { get; set; }

    public Guid UploadedByUserId { get; set; }

    public QuotationDocumentStatus Status { get; set; } = QuotationDocumentStatus.Uploaded;
}
