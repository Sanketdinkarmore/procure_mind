using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class VendorNumberingTests
{
    [Fact]
    public void NextCode_StartsAtOne_WhenNoCodesExist()
    {
        Assert.Equal("VND-2026-0001", VendorNumbering.NextCode([], 2026));
    }

    [Fact]
    public void NextCode_ContinuesAfterHighestSequence()
    {
        string[] codes = ["VND-2026-0001", "VND-2026-0007", "VND-2026-0003"];

        Assert.Equal("VND-2026-0008", VendorNumbering.NextCode(codes, 2026));
    }

    [Fact]
    public void NextCode_IgnoresOtherYearsAndUnrelatedCodes()
    {
        string[] codes = ["VND-2025-0042", "ACME-2026-0099", "VND-2026-0002"];

        Assert.Equal("VND-2026-0003", VendorNumbering.NextCode(codes, 2026));
    }

    [Fact]
    public void NextCode_IgnoresMalformedSuffixes()
    {
        string[] codes = ["VND-2026-ABC", "VND-2026-0004"];

        Assert.Equal("VND-2026-0005", VendorNumbering.NextCode(codes, 2026));
    }

    [Fact]
    public void NextCode_KeepsGrowingPastFourDigits()
    {
        Assert.Equal("VND-2026-10000", VendorNumbering.NextCode(["VND-2026-9999"], 2026));
    }
}
