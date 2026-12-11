using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;

namespace ProcureMind.UnitTests.Procurement;

public class PurchaseOrderLifecycleTests
{
    [Fact]
    public void Only_a_fully_received_order_can_be_closed()
    {
        Assert.True(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.FullyReceived));

        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.Draft));
        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.PendingApproval));
        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.Approved));
        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.Issued));
        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.PartiallyReceived));
        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.Closed));
        Assert.False(PurchaseOrderLifecycle.CanClose(PurchaseOrderStatus.Cancelled));
    }

    [Fact]
    public void Goods_can_only_be_received_on_an_issued_or_partially_received_order()
    {
        Assert.True(PurchaseOrderLifecycle.CanReceive(PurchaseOrderStatus.Issued));
        Assert.True(PurchaseOrderLifecycle.CanReceive(PurchaseOrderStatus.PartiallyReceived));

        Assert.False(PurchaseOrderLifecycle.CanReceive(PurchaseOrderStatus.FullyReceived));
        Assert.False(PurchaseOrderLifecycle.CanReceive(PurchaseOrderStatus.Approved));
        Assert.False(PurchaseOrderLifecycle.CanReceive(PurchaseOrderStatus.Draft));
    }

    [Fact]
    public void Draft_and_pending_orders_cannot_be_amended()
    {
        Assert.False(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.Draft));
        Assert.False(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.PendingApproval));
        Assert.False(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.Cancelled));
        Assert.False(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.Closed));

        Assert.True(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.Approved));
        Assert.True(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.Issued));
        Assert.True(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.PartiallyReceived));
        Assert.True(PurchaseOrderLifecycle.CanAmend(PurchaseOrderStatus.FullyReceived));
    }

    [Fact]
    public void Emailing_requires_an_issued_order_and_is_not_allowed_after_closure()
    {
        Assert.True(PurchaseOrderLifecycle.CanEmail(PurchaseOrderStatus.Issued));
        Assert.True(PurchaseOrderLifecycle.CanEmail(PurchaseOrderStatus.PartiallyReceived));
        Assert.True(PurchaseOrderLifecycle.CanEmail(PurchaseOrderStatus.FullyReceived));

        Assert.False(PurchaseOrderLifecycle.CanEmail(PurchaseOrderStatus.Draft));
        Assert.False(PurchaseOrderLifecycle.CanEmail(PurchaseOrderStatus.PendingApproval));
        Assert.False(PurchaseOrderLifecycle.CanEmail(PurchaseOrderStatus.Closed));
    }

    [Fact]
    public void A_fully_received_order_cannot_be_cancelled()
    {
        Assert.False(PurchaseOrderLifecycle.CanCancel(PurchaseOrderStatus.FullyReceived));
        Assert.False(PurchaseOrderLifecycle.CanCancel(PurchaseOrderStatus.Closed));
        Assert.False(PurchaseOrderLifecycle.CanCancel(PurchaseOrderStatus.Cancelled));

        Assert.True(PurchaseOrderLifecycle.CanCancel(PurchaseOrderStatus.Issued));
        Assert.True(PurchaseOrderLifecycle.CanCancel(PurchaseOrderStatus.PartiallyReceived));
    }
}
