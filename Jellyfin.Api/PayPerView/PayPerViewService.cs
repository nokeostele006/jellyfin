using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// Default <see cref="IPayPerViewService"/> implementation.
/// </summary>
public sealed class PayPerViewService : IPayPerViewService
{
    /// <summary>
    /// The key of the named configuration store.
    /// </summary>
    public const string ConfigurationKey = "payperview";

    private const int MaxAncestorDepth = 8;
    private const int MaxExpiryMinutes = 10080;
    private const int MaxRentalDays = 3650;
    private const string ReferenceAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int ReferenceLength = 8;
    private const int MinRefreshIntervalSeconds = 2;

    private readonly IConfigurationManager _configurationManager;
    private readonly PayPerViewStore _store;
    private readonly ILibraryManager _libraryManager;
    private readonly IReadOnlyList<IPayPerViewPaymentProvider> _providers;
    private readonly ILogger<PayPerViewService> _logger;
    private readonly Lock _refreshLock = new();
    private readonly Dictionary<string, DateTime> _lastRefreshUtc = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="PayPerViewService"/> class.
    /// </summary>
    /// <param name="configurationManager">Instance of the <see cref="IConfigurationManager"/> interface.</param>
    /// <param name="store">The pay-per-view store.</param>
    /// <param name="libraryManager">Instance of the <see cref="ILibraryManager"/> interface.</param>
    /// <param name="providers">The payment providers.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{PayPerViewService}"/> interface.</param>
    public PayPerViewService(
        IConfigurationManager configurationManager,
        PayPerViewStore store,
        ILibraryManager libraryManager,
        IEnumerable<IPayPerViewPaymentProvider> providers,
        ILogger<PayPerViewService> logger)
    {
        _configurationManager = configurationManager;
        _store = store;
        _libraryManager = libraryManager;
        _providers = providers.ToList();
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsEnabled => GetConfiguration().Enabled;

    /// <inheritdoc />
    public PayPerViewConfiguration GetConfiguration()
    {
        try
        {
            return _configurationManager.GetConfiguration<PayPerViewConfiguration>(ConfigurationKey)
                   ?? new PayPerViewConfiguration();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ResourceNotFoundException)
        {
            _logger.LogError(ex, "Failed to load the pay-per-view configuration");
            return new PayPerViewConfiguration();
        }
    }

    /// <inheritdoc />
    public void UpdateConfiguration(PayPerViewConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        configuration.OrderExpiryMinutes = Math.Clamp(configuration.OrderExpiryMinutes, 1, MaxExpiryMinutes);
        _configurationManager.SaveConfiguration(ConfigurationKey, configuration);
    }

    /// <inheritdoc />
    public bool IsProviderAvailable(string provider)
    {
        var configuration = GetConfiguration();
        if (!configuration.Enabled)
        {
            return false;
        }

        var paymentProvider = GetProvider(provider);
        return paymentProvider is not null && paymentProvider.IsAvailable(configuration);
    }

    /// <inheritdoc />
    public PayPerViewItemPrice? GetPrice(Guid itemId)
    {
        if (!IsEnabled)
        {
            return null;
        }

        foreach (var id in GetItemAndAncestorIds(itemId))
        {
            var price = _store.GetPrice(id);
            if (price is not null && price.Enabled)
            {
                return price;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public bool RequiresPurchase(Guid itemId) => GetPrice(itemId) is not null;

    /// <inheritdoc />
    public bool HasAccess(Guid userId, Guid itemId)
    {
        if (GetPrice(itemId) is null)
        {
            return true;
        }

        return _store.HasActiveOrder(userId, GetItemAndAncestorIds(itemId), DateTime.UtcNow);
    }

    /// <inheritdoc />
    public async Task<PayPerViewOrder> CreateOrderAsync(
        Guid userId,
        Guid itemId,
        string provider,
        bool rental,
        CancellationToken cancellationToken)
    {
        var configuration = GetConfiguration();
        if (!configuration.Enabled)
        {
            throw new InvalidOperationException("Pay-per-view belum diaktifkan.");
        }

        var price = GetPrice(itemId)
                    ?? throw new InvalidOperationException("Item ini tidak ditandai sebagai pay-per-view.");
        var paymentProvider = GetProvider(provider)
                              ?? throw new InvalidOperationException("Metode pembayaran tidak dikenal.");
        if (!paymentProvider.IsAvailable(configuration))
        {
            throw new InvalidOperationException("Metode pembayaran belum dikonfigurasi.");
        }

        var isTrakteer = string.Equals(paymentProvider.Name, PayPerViewProviders.Trakteer, StringComparison.Ordinal);
        if (rental && price.RentalDays <= 0)
        {
            throw new InvalidOperationException("Item ini tidak bisa disewa.");
        }

        var amount = rental
            ? (isTrakteer ? price.RentalPriceIdr : price.RentalPriceUsdt)
            : (isTrakteer ? price.PriceIdr : price.PriceUsdt);
        if (amount <= 0)
        {
            throw new InvalidOperationException("Harga untuk metode pembayaran ini belum diatur.");
        }

        var now = DateTime.UtcNow;
        var itemIds = GetItemAndAncestorIds(itemId);
        if (_store.HasPermanentOrder(userId, itemIds))
        {
            throw new InvalidOperationException("Item ini sudah dibeli.");
        }

        if (rental && _store.HasActiveOrder(userId, itemIds, now))
        {
            throw new InvalidOperationException("Sewa untuk item ini masih aktif.");
        }

        var existing = _store.GetPendingOrder(userId, price.ItemId, paymentProvider.Name, rental, now);
        if (existing is not null)
        {
            await RefreshOrdersAsync([existing], configuration, cancellationToken, false).ConfigureAwait(false);
            if (existing.Status is PayPerViewOrderStatus.Pending or PayPerViewOrderStatus.Paid)
            {
                return existing;
            }
        }

        var order = new PayPerViewOrder
        {
            Id = Guid.NewGuid(),
            ItemId = price.ItemId,
            UserId = userId,
            Provider = paymentProvider.Name,
            Reference = GenerateReference(),
            Amount = amount,
            Currency = isTrakteer ? "IDR" : "USDT",
            RentalDays = rental ? price.RentalDays : 0,
            Status = PayPerViewOrderStatus.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(configuration.OrderExpiryMinutes)
        };

        var payment = await paymentProvider.CreatePaymentAsync(order, configuration, cancellationToken).ConfigureAwait(false);
        order.PaymentId = payment.PaymentId;
        order.PaymentLink = payment.PaymentLink;
        order.Instructions = payment.Instructions;

        _store.AddOrder(order);
        _logger.LogInformation(
            "Created pay-per-view order {OrderId} for user {UserId} using {Provider}",
            order.Id,
            userId,
            order.Provider);

        return order;
    }

    /// <inheritdoc />
    public async Task<PayPerViewOrder?> GetOrderAsync(
        Guid orderId,
        Guid userId,
        bool isAdministrator,
        CancellationToken cancellationToken)
    {
        var order = _store.GetOrder(orderId);
        if (order is null)
        {
            return null;
        }

        if (!isAdministrator && !order.UserId.Equals(userId))
        {
            return null;
        }

        await RefreshOrdersAsync([order], GetConfiguration(), cancellationToken, true).ConfigureAwait(false);
        return order;
    }

    /// <inheritdoc />
    public IReadOnlyList<PayPerViewOrder> GetOrders(Guid? userId) => _store.GetOrders(userId);

    /// <inheritdoc />
    public async Task<int> ReconcileTrakteerAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            return 0;
        }

        var pending = _store.GetOrders()
            .Where(order => order.Status == PayPerViewOrderStatus.Pending
                            && string.Equals(order.Provider, PayPerViewProviders.Trakteer, StringComparison.Ordinal))
            .ToList();

        if (pending.Count == 0)
        {
            return 0;
        }

        await RefreshOrdersAsync(pending, GetConfiguration(), cancellationToken, false).ConfigureAwait(false);
        return pending.Count(order => order.Status == PayPerViewOrderStatus.Paid);
    }

    /// <inheritdoc />
    public async Task<bool> HandleSendCryptoWebhookAsync(string paymentId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(paymentId))
        {
            return false;
        }

        var order = _store.GetPendingOrderByPaymentId(paymentId);
        if (order is null)
        {
            return false;
        }

        await RefreshOrdersAsync([order], GetConfiguration(), cancellationToken, false).ConfigureAwait(false);
        return order.Status == PayPerViewOrderStatus.Paid;
    }

    /// <inheritdoc />
    public IReadOnlyList<PayPerViewItemPrice> GetPrices() => _store.GetPrices();

    /// <inheritdoc />
    public void SetPrice(PayPerViewItemPrice price)
    {
        ArgumentNullException.ThrowIfNull(price);

        if (price.PriceIdr < 0 || price.PriceUsdt < 0 || price.RentalPriceIdr < 0 || price.RentalPriceUsdt < 0)
        {
            throw new ArgumentException("Harga tidak boleh negatif.", nameof(price));
        }

        if (price.RentalDays < 0 || price.RentalDays > MaxRentalDays)
        {
            throw new ArgumentException($"Durasi sewa harus antara 0 dan {MaxRentalDays} hari.", nameof(price));
        }

        var hasRentalPrice = price.RentalPriceIdr > 0 || price.RentalPriceUsdt > 0;
        if (price.RentalDays == 0 && hasRentalPrice)
        {
            throw new ArgumentException("Durasi sewa harus diisi.", nameof(price));
        }

        if (price.RentalDays > 0 && !hasRentalPrice)
        {
            throw new ArgumentException("Harga sewa belum diatur.", nameof(price));
        }

        if (price.PriceIdr <= 0 && price.PriceUsdt <= 0 && !hasRentalPrice)
        {
            throw new ArgumentException("Harga beli atau harga sewa harus diisi.", nameof(price));
        }

        if (_libraryManager.GetItemById<BaseItem>(price.ItemId) is null)
        {
            throw new InvalidOperationException("Item tidak ditemukan.");
        }

        _store.SetPrice(price);
    }

    /// <inheritdoc />
    public bool RemovePrice(Guid itemId) => _store.RemovePrice(itemId);

    /// <inheritdoc />
    public PayPerViewOrder GrantAccess(Guid userId, Guid itemId, int rentalDays)
    {
        if (GetPrice(itemId) is null)
        {
            throw new InvalidOperationException("Item ini tidak ditandai sebagai pay-per-view.");
        }

        if (rentalDays < 0 || rentalDays > MaxRentalDays)
        {
            throw new ArgumentException($"Durasi sewa harus antara 0 dan {MaxRentalDays} hari.", nameof(rentalDays));
        }

        var now = DateTime.UtcNow;
        var order = new PayPerViewOrder
        {
            Id = Guid.NewGuid(),
            ItemId = itemId,
            UserId = userId,
            Provider = PayPerViewProviders.Admin,
            Reference = "ADMIN",
            Amount = 0,
            Currency = "-",
            RentalDays = rentalDays,
            Status = PayPerViewOrderStatus.Paid,
            CreatedAtUtc = now,
            ExpiresAtUtc = now,
            PaidAtUtc = now,
            AccessExpiresAtUtc = rentalDays > 0 ? now.AddDays(rentalDays) : (DateTime?)null,
            Instructions = rentalDays > 0
                ? $"Akses diberikan oleh administrator selama {rentalDays} hari."
                : "Akses diberikan oleh administrator."
        };

        _store.AddOrder(order);
        return order;
    }

    /// <inheritdoc />
    public bool RevokeOrder(Guid orderId) => _store.RemoveOrder(orderId);

    private IPayPerViewPaymentProvider? GetProvider(string name)
    {
        foreach (var provider in _providers)
        {
            if (string.Equals(provider.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return provider;
            }
        }

        return null;
    }

    private IReadOnlyList<Guid> GetItemAndAncestorIds(Guid itemId)
    {
        var ids = new List<Guid> { itemId };
        var item = _libraryManager.GetItemById<BaseItem>(itemId);
        if (item is null)
        {
            return ids;
        }

        // Closest ancestors first, ending with the library folder, so the nearest price wins.
        foreach (var ancestorId in item.GetAncestorIds().Take(MaxAncestorDepth))
        {
            if (!ids.Contains(ancestorId))
            {
                ids.Add(ancestorId);
            }
        }

        return ids;
    }

    private string GenerateReference()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var chars = new char[ReferenceLength];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = ReferenceAlphabet[RandomNumberGenerator.GetInt32(ReferenceAlphabet.Length)];
            }

            var reference = "PPV-" + new string(chars);
            if (!_store.ReferenceExists(reference))
            {
                return reference;
            }
        }

        return "PPV-" + Guid.NewGuid().ToString("N");
    }

    private async Task RefreshOrdersAsync(
        IReadOnlyList<PayPerViewOrder> orders,
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken,
        bool throttle)
    {
        var now = DateTime.UtcNow;
        var pending = new List<PayPerViewOrder>();
        foreach (var order in orders)
        {
            if (order.Status != PayPerViewOrderStatus.Pending)
            {
                continue;
            }

            if (order.ExpiresAtUtc <= now)
            {
                order.Status = PayPerViewOrderStatus.Expired;
                _store.UpdateOrder(order);
                continue;
            }

            pending.Add(order);
        }

        if (pending.Count == 0)
        {
            return;
        }

        foreach (var group in pending.GroupBy(order => order.Provider, StringComparer.Ordinal))
        {
            var paymentProvider = GetProvider(group.Key);
            if (paymentProvider is null)
            {
                continue;
            }

            // Polling clients may ask very often; keep the load on the payment provider low.
            if (throttle && !TryBeginRefresh(group.Key))
            {
                continue;
            }

            IReadOnlyDictionary<Guid, PayPerViewPaymentStatus> statuses;
            try
            {
                statuses = await paymentProvider
                    .GetStatusesAsync(group.ToList(), configuration, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
            {
                // Keep the orders pending; the next poll or webhook retries the check.
                _logger.LogWarning(ex, "Failed to refresh pay-per-view orders using {Provider}", group.Key);
                continue;
            }

            foreach (var order in group)
            {
                if (statuses.TryGetValue(order.Id, out var status))
                {
                    ApplyStatus(order, status);
                }
            }
        }
    }

    private bool TryBeginRefresh(string provider)
    {
        lock (_refreshLock)
        {
            var now = DateTime.UtcNow;
            if (_lastRefreshUtc.TryGetValue(provider, out var last)
                && (now - last).TotalSeconds < MinRefreshIntervalSeconds)
            {
                return false;
            }

            _lastRefreshUtc[provider] = now;
            return true;
        }
    }

    private void ApplyStatus(PayPerViewOrder order, PayPerViewPaymentStatus status)
    {
        switch (status)
        {
            case PayPerViewPaymentStatus.Confirmed:
                var paidAt = DateTime.UtcNow;
                order.Status = PayPerViewOrderStatus.Paid;
                order.PaidAtUtc = paidAt;
                order.AccessExpiresAtUtc = order.RentalDays > 0 ? paidAt.AddDays(order.RentalDays) : (DateTime?)null;
                break;
            case PayPerViewPaymentStatus.Expired:
                order.Status = PayPerViewOrderStatus.Expired;
                break;
            case PayPerViewPaymentStatus.Failed:
                order.Status = PayPerViewOrderStatus.Failed;
                break;
            default:
                return;
        }

        _store.UpdateOrder(order);
        if (order.Status == PayPerViewOrderStatus.Paid)
        {
            _logger.LogInformation("Pay-per-view order {OrderId} is paid", order.Id);
        }
    }
}
