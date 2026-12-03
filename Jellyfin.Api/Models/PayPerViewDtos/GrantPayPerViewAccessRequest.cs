using System;
using System.ComponentModel.DataAnnotations;

namespace Jellyfin.Api.Models.PayPerViewDtos;

/// <summary>
/// Request to grant a user access to a pay-per-view item.
/// </summary>
public class GrantPayPerViewAccessRequest
{
    /// <summary>
    /// Gets or sets the id of the user.
    /// </summary>
    [Required]
    public Guid UserId { get; set; }

    /// <summary>
    /// Gets or sets the id of the item.
    /// </summary>
    [Required]
    public Guid ItemId { get; set; }

    /// <summary>
    /// Gets or sets the number of days the access lasts. Zero grants permanent access.
    /// </summary>
    public int RentalDays { get; set; }
}
