using System;
using Jellyfin.Api.PayPerView;

namespace Jellyfin.Api.Models.PayPerViewDtos;

/// <summary>
/// A pay-per-view order.
/// </summary>
public class PayPerViewOrderDto
{
    /// <summary>
    /// Gets or sets the order id.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the id of the item that is bought.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Gets or sets the id of the user the order belongs to.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Gets or sets the payment provider name.
    /// </summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the short code the buyer quotes when paying.
    /// </summary>
    public string Reference { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the amount to pay.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Gets or sets the currency of the amount.
    /// </summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the number of days a rental grants access. Zero means the purchase is permanent.
    /// </summary>
    public int RentalDays { get; set; }

    /// <summary>
    /// Gets or sets the order status.
    /// </summary>
    public PayPerViewOrderStatus Status { get; set; }

    /// <summary>
    /// Gets or sets the payment id assigned by the payment provider.
    /// </summary>
    public string? PaymentId { get; set; }

    /// <summary>
    /// Gets or sets the link the buyer opens to pay.
    /// </summary>
    public string? PaymentLink { get; set; }

    /// <summary>
    /// Gets or sets the instructions shown to the buyer.
    /// </summary>
    public string? Instructions { get; set; }

    /// <summary>
    /// Gets or sets the creation time in UTC.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the expiry time in UTC.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the time the payment was confirmed in UTC.
    /// </summary>
    public DateTime? PaidAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the moment access ends for a paid rental. Null means the access never expires.
    /// </summary>
    public DateTime? AccessExpiresAtUtc { get; set; }
}
