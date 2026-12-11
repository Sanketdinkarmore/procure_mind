namespace ProcureMind.Application.Procurement;

/// <summary>
/// Shared <c>PREFIX-YYYY-####</c> numbering. The database unique index is the real
/// guard; this only picks the next display number.
/// </summary>
public static class DocumentNumbering
{
    public static string BuildPrefix(string prefix, int year) => $"{prefix}-{year}-";

    public static string Next(string prefixLabel, IEnumerable<string> existingNumbers, int year)
    {
        var prefix = BuildPrefix(prefixLabel, year);
        var highest = 0;

        foreach (var number in existingNumbers)
        {
            if (string.IsNullOrWhiteSpace(number)
                || !number.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (int.TryParse(number[prefix.Length..], out var parsed) && parsed > highest)
            {
                highest = parsed;
            }
        }

        return $"{prefix}{highest + 1:D4}";
    }
}

public static class PurchaseOrderNumbering
{
    public const string Prefix = "PO";

    public static string NextNumber(IEnumerable<string> existingNumbers, int year) =>
        DocumentNumbering.Next(Prefix, existingNumbers, year);
}

public static class GoodsReceiptNumbering
{
    public const string Prefix = "GRN";

    public static string NextNumber(IEnumerable<string> existingNumbers, int year) =>
        DocumentNumbering.Next(Prefix, existingNumbers, year);
}
