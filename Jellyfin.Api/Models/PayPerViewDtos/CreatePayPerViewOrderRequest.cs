using System;
using System.ComponentModel.DataAnnotations;

namespace Jellyfin.Api.Models.PayPerViewDtos;

/// <summary>
/// Request to create a pay-per-view order.
/// </summary>
public class CreatePayPerViewOrderRequest
{
    /// <summary>
    /// Gets or sets the id of the item to buy.
    /// </summary>
    [Required]
    public Guid ItemId { get; set; }

    /// <summary>
    /// Gets or sets the payment provider name.
    /// </summary>
    [Required]
    public string Provider { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether to rent the item instead of buying it permanently.
    /// </summary>
    public bool Rental { get; set; }
}
