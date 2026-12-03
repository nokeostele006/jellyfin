using System;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The pay-per-view price of an item.
/// </summary>
public class PayPerViewItemPrice
{
    /// <summary>
    /// Gets or sets the id of the item the price applies to.
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Gets or sets the price in Indonesian Rupiah, used by Trakteer.
    /// </summary>
    public decimal PriceIdr { get; set; }

    /// <summary>
    /// Gets or sets the price in USDT, used by SendCrypto.
    /// </summary>
    public decimal PriceUsdt { get; set; }

    /// <summary>
    /// Gets or sets the rental price in Indonesian rupiah. Zero means the item cannot be rented
    /// with Trakteer.
    /// </summary>
    public decimal RentalPriceIdr { get; set; }

    /// <summary>
    /// Gets or sets the rental price in USDT. Zero means the item cannot be rented with SendCrypto.
    /// </summary>
    public decimal RentalPriceUsdt { get; set; }

    /// <summary>
    /// Gets or sets the number of days a rental grants access. Zero means the item cannot be rented.
    /// </summary>
    public int RentalDays { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the price is active.
    /// </summary>
    public bool Enabled { get; set; } = true;
}
