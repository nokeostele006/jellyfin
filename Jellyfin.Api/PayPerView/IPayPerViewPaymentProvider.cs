using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Configuration;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// A payment provider for pay-per-view orders.
/// </summary>
public interface IPayPerViewPaymentProvider
{
    /// <summary>
    /// Gets the provider name used in orders.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Checks whether the provider is enabled and configured.
    /// </summary>
    /// <param name="configuration">The pay-per-view configuration.</param>
    /// <returns><c>true</c> when the provider can be used.</returns>
    bool IsAvailable(PayPerViewConfiguration configuration);

    /// <summary>
    /// Creates the payment for an order.
    /// </summary>
    /// <param name="order">The order to pay.</param>
    /// <param name="configuration">The pay-per-view configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The payment details to show the buyer.</returns>
    Task<PayPerViewPaymentResult> CreatePaymentAsync(
        PayPerViewOrder order,
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken);

    /// <summary>
    /// Gets the current status of orders at the provider.
    /// </summary>
    /// <param name="orders">The orders to check.</param>
    /// <param name="configuration">The pay-per-view configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The status of each order by order id.</returns>
    Task<IReadOnlyDictionary<Guid, PayPerViewPaymentStatus>> GetStatusesAsync(
        IReadOnlyList<PayPerViewOrder> orders,
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken);
}
