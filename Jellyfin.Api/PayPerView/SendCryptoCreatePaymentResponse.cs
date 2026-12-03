using System.Text.Json.Serialization;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The response of the SendCrypto create payment endpoint.
/// </summary>
internal sealed class SendCryptoCreatePaymentResponse
{
    /// <summary>
    /// Gets or sets a value indicating whether the request succeeded.
    /// </summary>
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    /// <summary>
    /// Gets or sets the payment id.
    /// </summary>
    [JsonPropertyName("payment_id")]
    public string? PaymentId { get; set; }

    /// <summary>
    /// Gets or sets the hosted payment page link.
    /// </summary>
    [JsonPropertyName("link")]
    public string? Link { get; set; }

    /// <summary>
    /// Gets or sets the requested amount.
    /// </summary>
    [JsonPropertyName("amount_original")]
    public decimal? AmountOriginal { get; set; }

    /// <summary>
    /// Gets or sets the amount including the unique tail.
    /// </summary>
    [JsonPropertyName("amount_with_id")]
    public decimal? AmountWithId { get; set; }

    /// <summary>
    /// Gets or sets the order reference.
    /// </summary>
    [JsonPropertyName("external_id")]
    public string? ExternalId { get; set; }
}
