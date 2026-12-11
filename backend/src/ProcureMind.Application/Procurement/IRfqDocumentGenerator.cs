namespace ProcureMind.Application.Procurement;

public record RfqDocumentContext(
    string RfqNumber,
    string RequestNumber,
    string RequestTitle,
    string CurrencyCode,
    DateOnly IssueDate,
    DateOnly ClosingDate,
    string? Description,
    string CreatedByName,
    IReadOnlyList<RfqItemDto> Items,
    IReadOnlyList<RfqVendorDto> Vendors);

public interface IRfqDocumentGenerator
{
    Task<byte[]> GenerateAsync(RfqDocumentContext context, CancellationToken cancellationToken = default);
}