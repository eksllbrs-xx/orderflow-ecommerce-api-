using OrderFlow.Domain.Orders;

namespace OrderFlow.UnitTests.Orders;

public class OrderStatusTransitionsTests
{
    [Theory]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Paid)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Expired)]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.PaymentFailed)]
    [InlineData(OrderStatus.Paid, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Paid, OrderStatus.Refunded)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered)]
    public void Allowed_transitions(OrderStatus from, OrderStatus to) =>
        Assert.True(OrderStatusTransitions.CanMove(from, to));

    [Theory]
    [InlineData(OrderStatus.PendingPayment, OrderStatus.Shipped)] // cannot ship before payment
    [InlineData(OrderStatus.Paid, OrderStatus.Cancelled)]          // paid orders are refunded, not cancelled
    [InlineData(OrderStatus.Shipped, OrderStatus.Refunded)]
    [InlineData(OrderStatus.Expired, OrderStatus.Paid)]            // late payments are refunded instead (FR-12)
    [InlineData(OrderStatus.Delivered, OrderStatus.PendingPayment)]
    [InlineData(OrderStatus.Paid, OrderStatus.Paid)]
    public void Forbidden_transitions(OrderStatus from, OrderStatus to) =>
        Assert.False(OrderStatusTransitions.CanMove(from, to));

    [Fact]
    public void Every_status_is_covered_by_the_state_machine()
    {
        foreach (var status in Enum.GetValues<OrderStatus>())
        {
            _ = OrderStatusTransitions.NextStates(status); // throws if a status was forgotten
        }
    }

    [Fact]
    public void Final_states_have_no_way_out()
    {
        var final = Enum.GetValues<OrderStatus>().Where(OrderStatusTransitions.IsFinal);

        Assert.Equal(
            [OrderStatus.Delivered, OrderStatus.Cancelled, OrderStatus.Expired, OrderStatus.PaymentFailed, OrderStatus.Refunded],
            final);
    }

    [Fact]
    public void Only_pending_orders_hold_unpaid_stock()
    {
        Assert.Equal([OrderStatus.PendingPayment],
            Enum.GetValues<OrderStatus>().Where(OrderStatusTransitions.HoldsUnpaidStock));
    }
}
