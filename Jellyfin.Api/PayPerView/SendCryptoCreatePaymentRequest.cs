using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The request body of the SendCrypto create payment endpoint.
/// </summary>
internal sealed class SendCryptoCreatePaymentRequest
{
    /// <summary>
    /// Gets or sets the merchant wallets.
    /// </summary>
    [JsonPropertyName("wallets")]
    public IReadOnlyList<SendCryptoWallet> Wallets { get; set; } = [];

    /// <summary>
    /// Gets or sets the amount in USDT.
    /// </summary>
    [JsonPropertyName("amount")]
    public string Amount { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the webhook url called after a confirmed payment.
    /// </summary>
    [JsonPropertyName("webhook_url")]
    public string? WebhookUrl { get; set; }

    /// <summary>
    /// Gets or sets the order reference.
    /// </summary>
    [JsonPropertyName("external_id")]
    public string ExternalId { get; set; } = string.Empty;
}
