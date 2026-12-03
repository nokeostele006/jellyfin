namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The status of a pay-per-view order.
/// </summary>
public enum PayPerViewOrderStatus
{
    /// <summary>
    /// The order is waiting for payment.
    /// </summary>
    Pending = 0,

    /// <summary>
    /// The payment was confirmed and the item is unlocked.
    /// </summary>
    Paid = 1,

    /// <summary>
    /// The order expired before it was paid.
    /// </summary>
    Expired = 2,

    /// <summary>
    /// The payment failed.
    /// </summary>
    Failed = 3
}
