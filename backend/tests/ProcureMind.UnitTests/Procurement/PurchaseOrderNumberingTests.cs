using ProcureMind.Application.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class PurchaseOrderNumberingTests
{
    [Fact]
    public void Starts_at_one_for_a_new_year()
    {
        Assert.Equal("PO-2026-0001", PurchaseOrderNumbering.NextNumber([], 2026));
    }

    [Fact]
    public void Continues_after_the_highest_number()
    {
        var existing = new[] { "PO-2026-0001", "PO-2026-0007", "PO-2025-0042" };

        Assert.Equal("PO-2026-0008", PurchaseOrderNumbering.NextNumber(existing, 2026));
    }

    [Fact]
    public void Goods_receipts_use_their_own_prefix()
    {
        var existing = new[] { "GRN-2026-0002", "PO-2026-0010" };

        Assert.Equal("GRN-2026-0003", GoodsReceiptNumbering.NextNumber(existing, 2026));
    }
}
