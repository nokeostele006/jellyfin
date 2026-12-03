namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The payment details returned by a provider when an order is created.
/// </summary>
public sealed class PayPerViewPaymentResult
{
    /// <summary>
    /// Gets the payment id assigned by the provider.
    /// </summary>
    public string? PaymentId { get; init; }

    /// <summary>
    /// Gets the link the buyer opens to pay.
    /// </summary>
    public string? PaymentLink { get; init; }

    /// <summary>
    /// Gets the instructions shown to the buyer.
    /// </summary>
    public string? Instructions { get; init; }
}
