using System.Text.Json.Serialization;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// A support (tip) returned by the Trakteer public API.
/// </summary>
internal sealed class TrakteerSupport
{
    /// <summary>
    /// Gets or sets the creator name.
    /// </summary>
    [JsonPropertyName("creator_name")]
    public string? CreatorName { get; set; }

    /// <summary>
    /// Gets or sets the message left by the supporter.
    /// </summary>
    [JsonPropertyName("support_message")]
    public string? SupportMessage { get; set; }

    /// <summary>
    /// Gets or sets the number of units.
    /// </summary>
    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    /// <summary>
    /// Gets or sets the amount in Indonesian Rupiah.
    /// </summary>
    [JsonPropertyName("amount")]
    public decimal? Amount { get; set; }

    /// <summary>
    /// Gets or sets the unit name.
    /// </summary>
    [JsonPropertyName("unit_name")]
    public string? UnitName { get; set; }

    /// <summary>
    /// Gets or sets the support status.
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Gets or sets the time the support was last updated.
    /// </summary>
    [JsonPropertyName("updated_at")]
    public string? UpdatedAt { get; set; }

    /// <summary>
    /// Gets or sets the payment method.
    /// </summary>
    [JsonPropertyName("payment_method")]
    public string? PaymentMethod { get; set; }

    /// <summary>
    /// Gets or sets the order id.
    /// </summary>
    [JsonPropertyName("order_id")]
    public string? OrderId { get; set; }

    /// <summary>
    /// Gets or sets the supporter email.
    /// </summary>
    [JsonPropertyName("supporter_email")]
    public string? SupporterEmail { get; set; }
}
