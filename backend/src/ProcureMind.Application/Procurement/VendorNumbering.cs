namespace ProcureMind.Application.Procurement;

/// <summary>
/// Generates vendor codes in the form <c>VND-YYYY-####</c>. The database unique
/// index on <c>VendorCode</c> is the real guard against duplicate codes.
/// </summary>
public static class VendorNumbering
{
    public const string Prefix = "VND";

    public static string BuildPrefix(int year) => $"{Prefix}-{year}-";

    public static string NextCode(IEnumerable<string> existingCodes, int year)
    {
        var prefix = BuildPrefix(year);
        var highest = 0;

        foreach (var code in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(code)
                || !code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (int.TryParse(code[prefix.Length..], out var number) && number > highest)
            {
                highest = number;
            }
        }

        return $"{prefix}{highest + 1:D4}";
    }
}
