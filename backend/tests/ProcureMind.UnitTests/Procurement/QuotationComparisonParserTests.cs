using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class QuotationComparisonParserTests
{
    private static readonly Guid QuotationA = Guid.NewGuid();
    private static readonly Guid QuotationB = Guid.NewGuid();
    private static readonly Guid VendorA = Guid.NewGuid();
    private static readonly Guid VendorB = Guid.NewGuid();

    private static Dictionary<Guid, Guid> Allowed => new()
    {
        [QuotationA] = VendorA,
        [QuotationB] = VendorB
    };

    [Fact]
    public void Valid_answer_is_parsed_and_always_requires_human_review()
    {
        var json = $$"""
            {
              "recommendation": {
                "quotationId": "{{QuotationA}}",
                "vendorId": "{{VendorA}}",
                "reason": "Lowest total and fastest delivery."
              },
              "comparisons": [
                {
                  "quotationId": "{{QuotationB}}",
                  "advantages": ["Longer warranty"],
                  "disadvantages": ["Higher total"],
                  "risks": ["Warranty terms not stated"]
                }
              ],
              "tradeoffs": ["Price versus warranty"],
              "requiresHumanReview": false
            }
            """;

        var result = QuotationComparisonParser.Parse(json, Allowed);

        Assert.Equal(QuotationA, result.QuotationId);
        Assert.Equal(VendorA, result.VendorId);
        Assert.Equal("Lowest total and fastest delivery.", result.Reason);
        Assert.Single(result.Comparisons);
        Assert.Equal("Longer warranty", result.Comparisons[0].Advantages[0]);
        Assert.True(result.RequiresHumanReview);
    }

    [Fact]
    public void Recommendation_for_another_rfq_is_rejected()
    {
        var json = $$"""
            {
              "recommendation": {
                "quotationId": "{{Guid.NewGuid()}}",
                "vendorId": "{{VendorA}}",
                "reason": "Cheapest."
              }
            }
            """;

        var error = Assert.Throws<AppException>(() =>
            QuotationComparisonParser.Parse(json, Allowed));

        Assert.Equal(502, error.StatusCode);
        Assert.Contains("did not reference a quotation", error.Message);
    }

    [Fact]
    public void Recommendation_paired_with_the_wrong_vendor_is_rejected()
    {
        var json = $$"""
            {
              "recommendation": {
                "quotationId": "{{QuotationA}}",
                "vendorId": "{{VendorB}}",
                "reason": "Cheapest."
              }
            }
            """;

        var error = Assert.Throws<AppException>(() =>
            QuotationComparisonParser.Parse(json, Allowed));

        Assert.Contains("wrong vendor", error.Message);
    }

    [Fact]
    public void Missing_reason_is_rejected()
    {
        var json = $$"""
            {
              "recommendation": {
                "quotationId": "{{QuotationA}}",
                "vendorId": "{{VendorA}}",
                "reason": "   "
              }
            }
            """;

        Assert.Throws<AppException>(() => QuotationComparisonParser.Parse(json, Allowed));
    }

    [Fact]
    public void Malformed_json_is_rejected()
    {
        Assert.Throws<AppException>(() =>
            QuotationComparisonParser.Parse("not json at all", Allowed));
    }

    [Fact]
    public void Fenced_json_is_accepted()
    {
        var json = $$"""
            ```json
            {
              "recommendation": {
                "quotationId": "{{QuotationB}}",
                "vendorId": "{{VendorB}}",
                "reason": "Better warranty."
              }
            }
            ```
            """;

        var result = QuotationComparisonParser.Parse(json, Allowed);

        Assert.Equal(QuotationB, result.QuotationId);
    }

    [Fact]
    public void Comparison_notes_for_unknown_quotations_are_dropped()
    {
        var json = $$"""
            {
              "recommendation": {
                "quotationId": "{{QuotationA}}",
                "vendorId": "{{VendorA}}",
                "reason": "Lowest total."
              },
              "comparisons": [
                {
                  "quotationId": "{{Guid.NewGuid()}}",
                  "advantages": ["Invented"]
                },
                {
                  "quotationId": "{{QuotationB}}",
                  "advantages": ["Real"],
                  "disadvantages": [],
                  "risks": []
                }
              ]
            }
            """;

        var result = QuotationComparisonParser.Parse(json, Allowed);

        Assert.Single(result.Comparisons);
        Assert.Equal(QuotationB, result.Comparisons[0].QuotationId);
    }

    [Fact]
    public void Missing_optional_arrays_become_empty()
    {
        var json = $$"""
            {
              "recommendation": {
                "quotationId": "{{QuotationA}}",
                "vendorId": "{{VendorA}}",
                "reason": "Lowest total."
              }
            }
            """;

        var result = QuotationComparisonParser.Parse(json, Allowed);

        Assert.Empty(result.Comparisons);
        Assert.Empty(result.Tradeoffs);
    }
}
