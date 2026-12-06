namespace OrderFlow.Domain.Orders;

public enum OrderStatus
{
    PendingPayment = 0,
    Paid = 1,
    Shipped = 2,
    Delivered = 3,
    Cancelled = 4,
    Expired = 5,
    PaymentFailed = 6,
    Refunded = 7,
}

/// <summary>
/// The order state machine (FR-13). Every status change goes through <see cref="CanMove"/>,
/// so an impossible transition such as Delivered → PendingPayment cannot be written.
/// </summary>
public static class OrderStatusTransitions
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Allowed = new()
    {
        [OrderStatus.PendingPayment] = [OrderStatus.Paid, OrderStatus.Cancelled, OrderStatus.Expired, OrderStatus.PaymentFailed],
        [OrderStatus.Paid] = [OrderStatus.Shipped, OrderStatus.Refunded],
        [OrderStatus.Shipped] = [OrderStatus.Delivered],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = [],
        [OrderStatus.Expired] = [],
        [OrderStatus.PaymentFailed] = [],
        [OrderStatus.Refunded] = [],
    };

    public static bool CanMove(OrderStatus from, OrderStatus to) => Allowed[from].Contains(to);

    public static IReadOnlyList<OrderStatus> NextStates(OrderStatus from) => Allowed[from];

    /// <summary>No further changes are possible.</summary>
    public static bool IsFinal(OrderStatus status) => Allowed[status].Length == 0;

    /// <summary>The order still holds reserved stock that must be returned if it does not complete.</summary>
    public static bool HoldsUnpaidStock(OrderStatus status) => status == OrderStatus.PendingPayment;
}
