using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class RfqNumberingTests
{
    [Fact]
    public void NextNumber_starts_at_one_when_no_numbers_exist()
    {
        var number = RfqNumbering.NextNumber([], 2026);

        Assert.Equal("RFQ-2026-0001", number);
    }

    [Fact]
    public void NextNumber_increments_the_highest_matching_year()
    {
        var number = RfqNumbering.NextNumber(
            ["RFQ-2026-0001", "RFQ-2026-0007", "RFQ-2026-0003"],
            2026);

        Assert.Equal("RFQ-2026-0008", number);
    }

    [Fact]
    public void NextNumber_ignores_other_years_and_other_prefixes()
    {
        var number = RfqNumbering.NextNumber(
            ["RFQ-2025-0042", "VND-2026-0009", "RFQ-2026-0002"],
            2026);

        Assert.Equal("RFQ-2026-0003", number);
    }

    [Fact]
    public void NextNumber_ignores_values_it_cannot_parse()
    {
        var number = RfqNumbering.NextNumber(["RFQ-2026-0004", "RFQ-2026-ABC"], 2026);

        Assert.Equal("RFQ-2026-0005", number);
    }
}
