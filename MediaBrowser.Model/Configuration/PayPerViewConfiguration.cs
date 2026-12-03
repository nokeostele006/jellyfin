namespace MediaBrowser.Model.Configuration;

/// <summary>
/// Configuration for pay-per-view items.
/// </summary>
public class PayPerViewConfiguration
{
    /// <summary>
    /// Gets or sets a value indicating whether pay-per-view is enabled.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets how long a pending order stays valid, in minutes.
    /// </summary>
    public int OrderExpiryMinutes { get; set; } = 60;

    /// <summary>
    /// Gets or sets the public base url of this server, used to build payment webhook urls.
    /// </summary>
    /// <remarks>
    /// For example <c>https://media.example.com</c>. Leave empty to disable webhook callbacks;
    /// orders are then confirmed when their status is polled.
    /// </remarks>
    public string WebhookBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether Trakteer is offered as a payment method.
    /// </summary>
    public bool TrakteerEnabled { get; set; }

    /// <summary>
    /// Gets or sets the Trakteer API key used to read recent supports.
    /// </summary>
    public string TrakteerApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the token sent by Trakteer in the <c>X-Webhook-Token</c> header.
    /// </summary>
    public string TrakteerWebhookToken { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the Trakteer page url shown to buyers.
    /// </summary>
    public string TrakteerPageUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the base url of the Trakteer public API.
    /// </summary>
    public string TrakteerApiBaseUrl { get; set; } = "https://api.trakteer.id/v1/public";

    /// <summary>
    /// Gets or sets the comma separated support statuses that count as paid.
    /// </summary>
    public string TrakteerPaidStatuses { get; set; } = "success,paid,completed,settled";

    /// <summary>
    /// Gets or sets a value indicating whether SendCrypto is offered as a payment method.
    /// </summary>
    public bool SendCryptoEnabled { get; set; }

    /// <summary>
    /// Gets or sets the base url of the SendCrypto API.
    /// </summary>
    public string SendCryptoBaseUrl { get; set; } = "https://sendcrypto.me";

    /// <summary>
    /// Gets or sets the SendCrypto wallets as a JSON array.
    /// </summary>
    /// <remarks>
    /// For example <c>[{"blockchain":"tron","contract":"usdt","address":"T..."}]</c>.
    /// </remarks>
    public string SendCryptoWallets { get; set; } = string.Empty;
}
