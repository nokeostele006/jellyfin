using System;

namespace Jellyfin.Api.Models.PayPerViewDtos;

/// <summary>
/// Pay-per-view information about an item.
/// </summary>
public class PayPerViewItemInfoDto
{
    /// <summary>
    /// Gets or sets the id of the requested item.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Gets or sets the id of the item the price applies to, which may be an ancestor of the requested item.
    /// </summary>
    public Guid? PriceItemId { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether pay-per-view is enabled.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item requires a purchase.
    /// </summary>
    public bool RequiresPurchase { get; set; }

    /// <summary>
    /// Gets or sets the price in Indonesian Rupiah.
    /// </summary>
    public decimal PriceIdr { get; set; }

    /// <summary>
    /// Gets or sets the price in USDT.
    /// </summary>
    public decimal PriceUsdt { get; set; }

    /// <summary>
    /// Gets or sets the rental price in Indonesian rupiah.
    /// </summary>
    public decimal RentalPriceIdr { get; set; }

    /// <summary>
    /// Gets or sets the rental price in USDT.
    /// </summary>
    public decimal RentalPriceUsdt { get; set; }

    /// <summary>
    /// Gets or sets the number of days a rental grants access. Zero means the item cannot be rented.
    /// </summary>
    public int RentalDays { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the requesting user may play the item.
    /// </summary>
    public bool HasAccess { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Trakteer can be used.
    /// </summary>
    public bool TrakteerAvailable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether SendCrypto can be used.
    /// </summary>
    public bool SendCryptoAvailable { get; set; }
}
