using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class InvoiceNumberingTests
{
    [Theory]
    [InlineData("INV-2026-010", "INV2026010")]
    [InlineData("inv 2026 / 010", "INV2026010")]
    [InlineData("INV/2026/010", "INV2026010")]
    public void Invoice_numbers_compare_without_case_or_punctuation(string input, string expected)
    {
        Assert.Equal(expected, InvoiceNumbering.Normalize(input));
    }

    [Fact]
    public void An_empty_invoice_number_is_not_a_duplicate_key()
    {
        Assert.Equal(string.Empty, InvoiceNumbering.Normalize("  "));
        Assert.Equal(string.Empty, InvoiceNumbering.Normalize(null));
    }
}
