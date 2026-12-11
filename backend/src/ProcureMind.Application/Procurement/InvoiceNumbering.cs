namespace ProcureMind.Application.Procurement;

/// <summary>Invoice-number duplicate protection: compare punctuation- and case-free.</summary>
public static class InvoiceNumbering
{
    public static string Normalize(string? invoiceNumber)
    {
        if (string.IsNullOrWhiteSpace(invoiceNumber))
        {
            return string.Empty;
        }

        var characters = invoiceNumber
            .Where(char.IsLetterOrDigit)
            .Select(char.ToUpperInvariant)
            .ToArray();

        return new string(characters);
    }
}
