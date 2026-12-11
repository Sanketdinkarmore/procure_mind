namespace ProcureMind.Application.Procurement;

public record AttachmentDto(
    Guid Id,
    string OwnerType,
    Guid OwnerId,
    string FileName,
    string ContentType,
    long FileSize,
    string? Description,
    string UploadedByName,
    DateTime CreatedAtUtc);

public record AttachmentListDto(
    IReadOnlyList<AttachmentDto> Items,
    bool CanUpload);

public record AttachmentFile(Stream Stream, string ContentType, string FileName);

public interface IAttachmentService
{
    Task<AttachmentListDto> ListAsync(
        string ownerType,
        Guid ownerId,
        CancellationToken cancellationToken = default);

    Task<AttachmentDto> UploadAsync(
        string ownerType,
        Guid ownerId,
        Stream content,
        string fileName,
        string contentType,
        long fileSize,
        string? description,
        CancellationToken cancellationToken = default);

    Task<AttachmentFile> DownloadAsync(Guid id, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public static class AttachmentOwnerTypes
{
    public const string PurchaseRequest = "PURCHASE_REQUEST";
    public const string GoodsReceipt = "GOODS_RECEIPT";
}
