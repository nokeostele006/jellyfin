using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Jellyfin.Extensions.Json;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// File backed store for pay-per-view prices and orders.
/// </summary>
public sealed class PayPerViewStore
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonDefaults.Options)
    {
        WriteIndented = true
    };

    private readonly Lock _lock = new();
    private readonly string _filePath;
    private readonly ILogger<PayPerViewStore> _logger;
    private List<PayPerViewItemPrice>? _prices;
    private List<PayPerViewOrder>? _orders;

    /// <summary>
    /// Initializes a new instance of the <see cref="PayPerViewStore"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{PayPerViewStore}"/> interface.</param>
    public PayPerViewStore(IApplicationPaths applicationPaths, ILogger<PayPerViewStore> logger)
    {
        ArgumentNullException.ThrowIfNull(applicationPaths);
        _filePath = Path.Combine(applicationPaths.ConfigurationDirectoryPath, "payperview-data.json");
        _logger = logger;
    }

    /// <summary>
    /// Gets all item prices.
    /// </summary>
    /// <returns>A copy of the stored prices.</returns>
    public IReadOnlyList<PayPerViewItemPrice> GetPrices()
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _prices!.ToList();
        }
    }

    /// <summary>
    /// Gets the price of an item.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <returns>The stored price, or <c>null</c> when the item has no price.</returns>
    public PayPerViewItemPrice? GetPrice(Guid itemId)
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _prices!.Find(price => price.ItemId.Equals(itemId));
        }
    }

    /// <summary>
    /// Adds or replaces the price of an item.
    /// </summary>
    /// <param name="price">The price to store.</param>
    public void SetPrice(PayPerViewItemPrice price)
    {
        ArgumentNullException.ThrowIfNull(price);

        lock (_lock)
        {
            EnsureLoaded();
            var index = _prices!.FindIndex(existing => existing.ItemId.Equals(price.ItemId));
            if (index < 0)
            {
                _prices.Add(price);
            }
            else
            {
                _prices[index] = price;
            }

            Save();
        }
    }

    /// <summary>
    /// Removes the price of an item.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <returns><c>true</c> when a price was removed.</returns>
    public bool RemovePrice(Guid itemId)
    {
        lock (_lock)
        {
            EnsureLoaded();
            var removed = _prices!.RemoveAll(price => price.ItemId.Equals(itemId)) > 0;
            if (removed)
            {
                Save();
            }

            return removed;
        }
    }

    /// <summary>
    /// Gets orders, optionally filtered by user.
    /// </summary>
    /// <param name="userId">The user id to filter by, or <c>null</c> for all orders.</param>
    /// <returns>A copy of the stored orders.</returns>
    public IReadOnlyList<PayPerViewOrder> GetOrders(Guid? userId = null)
    {
        lock (_lock)
        {
            EnsureLoaded();
            var orders = _orders!;
            if (!userId.HasValue)
            {
                return orders.ToList();
            }

            var id = userId.Value;
            return orders.Where(order => order.UserId.Equals(id)).ToList();
        }
    }

    /// <summary>
    /// Gets an order by id.
    /// </summary>
    /// <param name="orderId">The order id.</param>
    /// <returns>The stored order, or <c>null</c> when it does not exist.</returns>
    public PayPerViewOrder? GetOrder(Guid orderId)
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _orders!.Find(order => order.Id.Equals(orderId));
        }
    }

    /// <summary>
    /// Gets the newest pending order of a user for an item, provider and access type.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="itemId">The item id.</param>
    /// <param name="provider">The provider name.</param>
    /// <param name="rental">Whether the order is a rental.</param>
    /// <param name="nowUtc">The current time in UTC.</param>
    /// <returns>The pending order, or <c>null</c> when there is none.</returns>
    public PayPerViewOrder? GetPendingOrder(Guid userId, Guid itemId, string provider, bool rental, DateTime nowUtc)
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _orders!.FindLast(order => order.Status == PayPerViewOrderStatus.Pending
                                             && order.UserId.Equals(userId)
                                             && order.ItemId.Equals(itemId)
                                             && string.Equals(order.Provider, provider, StringComparison.Ordinal)
                                             && (order.RentalDays > 0) == rental
                                             && order.ExpiresAtUtc > nowUtc);
        }
    }

    /// <summary>
    /// Gets a pending order by the payment id assigned by the provider.
    /// </summary>
    /// <param name="paymentId">The payment id.</param>
    /// <returns>The pending order, or <c>null</c> when there is none.</returns>
    public PayPerViewOrder? GetPendingOrderByPaymentId(string paymentId)
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _orders!.Find(order => order.Status == PayPerViewOrderStatus.Pending
                                          && string.Equals(order.PaymentId, paymentId, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// Checks whether a user currently has access to any of the given items.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="itemIds">The item ids to check.</param>
    /// <param name="nowUtc">The current time in UTC.</param>
    /// <returns><c>true</c> when a permanent purchase or an unexpired rental exists for one of the items.</returns>
    public bool HasActiveOrder(Guid userId, IReadOnlyList<Guid> itemIds, DateTime nowUtc)
        => HasOrder(userId, itemIds, order => !order.AccessExpiresAtUtc.HasValue || order.AccessExpiresAtUtc.Value > nowUtc);

    /// <summary>
    /// Checks whether a user has permanently bought any of the given items.
    /// </summary>
    /// <param name="userId">The user id.</param>
    /// <param name="itemIds">The item ids to check.</param>
    /// <returns><c>true</c> when a permanent purchase exists for one of the items.</returns>
    public bool HasPermanentOrder(Guid userId, IReadOnlyList<Guid> itemIds)
        => HasOrder(userId, itemIds, order => !order.AccessExpiresAtUtc.HasValue);

    /// <summary>
    /// Checks whether an order reference is already in use.
    /// </summary>
    /// <param name="reference">The reference to check.</param>
    /// <returns><c>true</c> when the reference is in use.</returns>
    public bool ReferenceExists(string reference)
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _orders!.Exists(order => string.Equals(order.Reference, reference, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// Adds a new order.
    /// </summary>
    /// <param name="order">The order to add.</param>
    public void AddOrder(PayPerViewOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        lock (_lock)
        {
            EnsureLoaded();
            _orders!.Add(order);
            Save();
        }
    }

    /// <summary>
    /// Replaces an existing order, or adds it when it does not exist yet.
    /// </summary>
    /// <param name="order">The order to save.</param>
    public void UpdateOrder(PayPerViewOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        lock (_lock)
        {
            EnsureLoaded();
            var index = _orders!.FindIndex(existing => existing.Id.Equals(order.Id));
            if (index < 0)
            {
                _orders.Add(order);
            }
            else
            {
                _orders[index] = order;
            }

            Save();
        }
    }

    /// <summary>
    /// Removes an order.
    /// </summary>
    /// <param name="orderId">The order id.</param>
    /// <returns><c>true</c> when an order was removed.</returns>
    public bool RemoveOrder(Guid orderId)
    {
        lock (_lock)
        {
            EnsureLoaded();
            var removed = _orders!.RemoveAll(order => order.Id.Equals(orderId)) > 0;
            if (removed)
            {
                Save();
            }

            return removed;
        }
    }

    private bool HasOrder(Guid userId, IReadOnlyList<Guid> itemIds, Func<PayPerViewOrder, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(predicate);

        lock (_lock)
        {
            EnsureLoaded();
            foreach (var order in _orders!)
            {
                if (order.Status != PayPerViewOrderStatus.Paid
                    || !order.UserId.Equals(userId)
                    || !predicate(order))
                {
                    continue;
                }

                foreach (var itemId in itemIds)
                {
                    if (order.ItemId.Equals(itemId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    private void EnsureLoaded()
    {
        if (_prices is not null)
        {
            return;
        }

        var (prices, orders) = ReadData();
        _prices = prices;
        _orders = orders;
    }

    private (List<PayPerViewItemPrice> Prices, List<PayPerViewOrder> Orders) ReadData()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                var data = JsonSerializer.Deserialize<PayPerViewStoreData>(json, _jsonOptions);
                if (data is not null)
                {
                    return (data.Prices ?? [], data.Orders ?? []);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            _logger.LogError(ex, "Failed to read pay-per-view data from {Path}", _filePath);
        }

        return ([], []);
    }

    private void Save()
    {
        var data = new PayPerViewStoreData
        {
            Prices = _prices,
            Orders = _orders
        };

        var json = JsonSerializer.Serialize(data, _jsonOptions);
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, true);
    }
}
