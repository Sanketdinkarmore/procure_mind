namespace ProcureMind.Application.Procurement;

/// <summary>
/// Generates RFQ numbers in the form <c>RFQ-YYYY-####</c>. The database unique
/// index on <c>RfqNumber</c> is the real guard against duplicates.
/// </summary>
public static class RfqNumbering
{
    public const string Prefix = "RFQ";

    public static string BuildPrefix(int year) => $"{Prefix}-{year}-";

    public static string NextNumber(IEnumerable<string> existingNumbers, int year)
    {
        var prefix = BuildPrefix(year);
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
