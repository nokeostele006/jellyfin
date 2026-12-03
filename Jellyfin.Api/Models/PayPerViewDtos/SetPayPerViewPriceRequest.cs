using System;
using System.ComponentModel.DataAnnotations;

namespace Jellyfin.Api.Models.PayPerViewDtos;

/// <summary>
/// Request to set the pay-per-view price of an item.
/// </summary>
public class SetPayPerViewPriceRequest
{
    /// <summary>
    /// Gets or sets the id of the item.
    /// </summary>
    [Required]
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
    /// Gets or sets the rental price in Indonesian rupiah.
    /// </summary>
    public decimal RentalPriceIdr { get; set; }

    /// <summary>
    /// Gets or sets the rental price in USDT.
    /// </summary>
    public decimal RentalPriceUsdt { get; set; }

    /// <summary>
    /// Gets or sets the number of days a rental grants access. Zero disables renting.
    /// </summary>
    public int RentalDays { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the price is active.
    /// </summary>
    public bool Enabled { get; set; } = true;
}
