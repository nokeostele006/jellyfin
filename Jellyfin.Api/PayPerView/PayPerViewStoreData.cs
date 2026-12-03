using System.Collections.Generic;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The persisted pay-per-view data.
/// </summary>
internal sealed class PayPerViewStoreData
{
    /// <summary>
    /// Gets or sets the item prices.
    /// </summary>
    public List<PayPerViewItemPrice>? Prices { get; set; }

    /// <summary>
    /// Gets or sets the orders.
    /// </summary>
    public List<PayPerViewOrder>? Orders { get; set; }
}
