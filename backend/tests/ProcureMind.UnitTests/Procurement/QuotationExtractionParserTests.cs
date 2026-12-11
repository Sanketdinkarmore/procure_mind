using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class QuotationExtractionParserTests
{
    [Fact]
    public void Parses_fenced_json_with_string_numbers()
    {
        const string json = """
            ```json
            {
              "documentType": "quotation",
              "vendorName": "Example Technologies",
              "quotationNumber": "QT-2026-001",
              "currency": "INR",
              "quotationDate": "2026-12-01",
              "expiryDate": "2026-12-31",
              "items": [
                {
                  "description": "27-inch QHD Monitor",
                  "quantity": "10",
                  "unitPrice": "18,000",
                  "taxRate": "18",
                  "lineTotal": "212,400",
                  "confidence": 0.96,
                  "evidence": "27-inch QHD Monitor - Qty 10"
                }
              ],
              "deliveryDays": 5,
              "warrantyMonths": 36,
              "paymentTerms": "Net 30",
              "subtotal": 180000,
              "taxTotal": 32400,
              "grandTotal": 212400,
              "warnings": ["Delivery date is implied"]
            }
            ```
            """;

        var draft = QuotationExtractionParser.Parse(json);

        Assert.Equal("Example Technologies", draft.VendorName);
        Assert.Equal("QT-2026-001", draft.QuotationNumber);
        Assert.Equal("INR", draft.CurrencyCode);
        Assert.Equal(new DateOnly(2026, 12, 1), draft.QuotationDate);
        Assert.Equal(5, draft.DeliveryDays);
        Assert.Equal(36, draft.WarrantyMonths);
        Assert.Equal("Net 30", draft.PaymentTerms);
        Assert.Single(draft.Items);
        Assert.Equal(10m, draft.Items[0].Quantity);
        Assert.Equal(18000m, draft.Items[0].UnitPrice);
        Assert.Equal(212400m, draft.Items[0].LineTotal);
        Assert.Equal(0.96m, draft.Items[0].Confidence);
        Assert.Single(draft.Warnings);
        Assert.Empty(draft.TotalMismatches);
    }

    [Fact]
    public void Flags_a_declared_total_that_does_not_match_the_items()
    {
        const string json = """
            {
              "items": [
                { "description": "Monitor", "quantity": 10, "unitPrice": 18000, "taxRate": 18 }
              ],
              "subtotal": 180000,
              "taxTotal": 32400,
              "grandTotal": 999999
            }
            """;

        var draft = QuotationExtractionParser.Parse(json);

        Assert.Single(draft.TotalMismatches);
        Assert.Contains("Grand total", draft.TotalMismatches[0]);
    }

    [Fact]
    public void Leaves_unknown_values_null_and_does_not_invent_totals()
    {
        const string json = """
            {
              "items": [
                { "description": "Cable", "quantity": null, "unitPrice": null }
              ]
            }
            """;

        var draft = QuotationExtractionParser.Parse(json);

        Assert.Null(draft.VendorName);
        Assert.Null(draft.QuotationDate);
        Assert.Null(draft.Subtotal);
        Assert.Null(draft.GrandTotal);
        Assert.Null(draft.Items[0].Quantity);
        Assert.Null(draft.Items[0].LineTotal);
        Assert.Empty(draft.TotalMismatches);
    }

    [Fact]
    public void Calculates_a_missing_line_total_from_quantity_price_and_tax()
    {
        const string json = """
            {
              "items": [
                { "description": "Keyboard", "quantity": 2, "unitPrice": 100, "taxRate": 18 }
              ]
            }
            """;

        var draft = QuotationExtractionParser.Parse(json);

        Assert.Equal(236m, draft.Items[0].LineTotal);
    }

    [Fact]
    public void Warns_when_no_line_items_are_extracted()
    {
        var draft = QuotationExtractionParser.Parse("""{ "items": [] }""");

        Assert.Empty(draft.Items);
        Assert.Contains(draft.Warnings, warning => warning.Contains("No line items"));
    }

    [Fact]
    public void Rejects_a_response_that_is_not_json()
    {
        Assert.Throws<InvalidOperationException>(
            () => QuotationExtractionParser.Parse("Sorry, I cannot read this document."));
    }
}
