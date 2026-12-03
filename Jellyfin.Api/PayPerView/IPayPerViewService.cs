using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Configuration;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// Service handling pay-per-view prices, orders and access checks.
/// </summary>
public interface IPayPerViewService
{
    /// <summary>
    /// Gets a value indicating whether pay-per-view is enabled.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Gets the current configuration.
    /// </summary>
    /// <returns>The current <see cref="PayPerViewConfiguration"/>.</returns>
    PayPerViewConfiguration GetConfiguration();

    /// <summary>
    /// Saves a new configuration.
    /// </summary>
    /// <param name="configuration">The configuration to save.</param>
    void UpdateConfiguration(PayPerViewConfiguration configuration);

    /// <summary>
    /// Checks whether a payment provider is enabled and configured.
    /// </summary>
    /// <param name="provider">The provider name.</param>
    /// <returns><c>true</c> when the provider can be used.</returns>
    bool IsProviderAvailable(string provider);

    /// <summary>
    /// Gets the active price of an item or of its closest priced ancestor.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <returns>The price, or <c>null</c> when the item is not pay-per-view.</returns>
    PayPerViewItemPrice? GetPrice(Guid itemId);

    /// <summary>
    /// Checks whether an item requires a purchase.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <returns><c>true</c> when the item is pay-per-view.</returns>
    bool RequiresPurchase(Guid itemId);

    /// <summary>
    /// Checks whether a user may play an item.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="itemId">The item id.</param>
    /// <returns><c>true</c> when the item is free or the user has paid for it.</returns>
    bool HasAccess(Guid userId, Guid itemId);

    /// <summary>
    /// Creates an order, or returns the pending order that already exists.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="itemId">The item id.</param>
    /// <param name="provider">The payment provider name.</param>
    /// <param name="rental">Whether to rent the item instead of buying it permanently.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The order.</returns>
    Task<PayPerViewOrder> CreateOrderAsync(Guid userId, Guid itemId, string provider, bool rental, CancellationToken cancellationToken);

    /// <summary>
    /// Gets an order and refreshes its status at the payment provider.
    /// </summary>
    /// <param name="orderId">The order id.</param>
    /// <param name="userId">The id of the requesting user.</param>
    /// <param name="isAdministrator">Whether the requesting user is an administrator.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The order, or <c>null</c> when it does not exist or belongs to another user.</returns>
    Task<PayPerViewOrder?> GetOrderAsync(Guid orderId, Guid userId, bool isAdministrator, CancellationToken cancellationToken);

    /// <summary>
    /// Gets orders, optionally filtered by user.
    /// </summary>
    /// <param name="userId">The user id to filter by, or <c>null</c> for all orders.</param>
    /// <returns>The orders.</returns>
    IReadOnlyList<PayPerViewOrder> GetOrders(Guid? userId);

    /// <summary>
    /// Matches pending Trakteer orders against recent supports.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of orders that became paid.</returns>
    Task<int> ReconcileTrakteerAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Verifies a SendCrypto payment and marks the matching order as paid.
    /// </summary>
    /// <param name="paymentId">The payment id reported by SendCrypto.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c> when the payment was confirmed.</returns>
    Task<bool> HandleSendCryptoWebhookAsync(string paymentId, CancellationToken cancellationToken);

    /// <summary>
    /// Gets all item prices.
    /// </summary>
    /// <returns>The prices.</returns>
    IReadOnlyList<PayPerViewItemPrice> GetPrices();

    /// <summary>
    /// Adds or replaces the price of an item.
    /// </summary>
    /// <param name="price">The price to store.</param>
    void SetPrice(PayPerViewItemPrice price);

    /// <summary>
    /// Removes the price of an item.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <returns><c>true</c> when a price was removed.</returns>
    bool RemovePrice(Guid itemId);

    /// <summary>
    /// Grants a user access to an item without a payment.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="itemId">The item id.</param>
    /// <param name="rentalDays">The number of days the access lasts, or zero for permanent access.</param>
    /// <returns>The created order.</returns>
    PayPerViewOrder GrantAccess(Guid userId, Guid itemId, int rentalDays);

    /// <summary>
    /// Removes an order, revoking the access it granted.
    /// </summary>
    /// <param name="orderId">The order id.</param>
    /// <returns><c>true</c> when an order was removed.</returns>
    bool RevokeOrder(Guid orderId);
}
