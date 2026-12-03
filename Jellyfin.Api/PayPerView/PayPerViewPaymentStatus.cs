namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The payment status reported by a provider.
/// </summary>
public enum PayPerViewPaymentStatus
{
    /// <summary>
    /// No payment has been confirmed yet.
    /// </summary>
    Pending = 0,

    /// <summary>
    /// The payment was confirmed.
    /// </summary>
    Confirmed = 1,

    /// <summary>
    /// The payment expired.
    /// </summary>
    Expired = 2,

    /// <summary>
    /// The payment failed.
    /// </summary>
    Failed = 3
}
