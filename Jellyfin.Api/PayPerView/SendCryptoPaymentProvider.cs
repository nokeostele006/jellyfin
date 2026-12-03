using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Extensions.Json;
using MediaBrowser.Common.Net;
using MediaBrowser.Model.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// Payment provider using the SendCrypto hosted payment pages.
/// </summary>
public sealed class SendCryptoPaymentProvider : IPayPerViewPaymentProvider
{
    private const string DefaultBaseUrl = "https://sendcrypto.me";
    private const decimal AmountTolerance = 0.000001m;

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonDefaults.Options);
    private static readonly JsonSerializerOptions _walletJsonOptions = new(JsonDefaults.Options)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SendCryptoPaymentProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SendCryptoPaymentProvider"/> class.
    /// </summary>
    /// <param name="httpClientFactory">Instance of the <see cref="IHttpClientFactory"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{SendCryptoPaymentProvider}"/> interface.</param>
    public SendCryptoPaymentProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<SendCryptoPaymentProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => PayPerViewProviders.SendCrypto;

    /// <inheritdoc />
    public bool IsAvailable(PayPerViewConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.SendCryptoEnabled && TryGetWallets(configuration, out _);
    }

    /// <inheritdoc />
    public async Task<PayPerViewPaymentResult> CreatePaymentAsync(
        PayPerViewOrder order,
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(configuration);

        if (!TryGetWallets(configuration, out var wallets))
        {
            throw new InvalidOperationException("SendCrypto wallets are not configured.");
        }

        var request = new SendCryptoCreatePaymentRequest
        {
            Wallets = wallets,
            Amount = order.Amount.ToString("0.######", CultureInfo.InvariantCulture),
            ExternalId = order.Reference,
            WebhookUrl = BuildWebhookUrl(configuration)
        };

        var client = _httpClientFactory.CreateClient(NamedClient.Default);
        using var content = new StringContent(
            JsonSerializer.Serialize(request, _jsonOptions),
            Encoding.UTF8,
            MediaTypeNames.Application.Json);
        using var response = await client
            .PostAsync(new Uri(GetBaseUrl(configuration) + "/create", UriKind.Absolute), content, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var result = JsonSerializer.Deserialize<SendCryptoCreatePaymentResponse>(body, _jsonOptions);
        if (result is null || !result.Ok || string.IsNullOrEmpty(result.PaymentId) || string.IsNullOrEmpty(result.Link))
        {
            throw new InvalidOperationException("SendCrypto did not return a payment link.");
        }

        return new PayPerViewPaymentResult
        {
            PaymentId = result.PaymentId,
            PaymentLink = result.Link
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, PayPerViewPaymentStatus>> GetStatusesAsync(
        IReadOnlyList<PayPerViewOrder> orders,
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentNullException.ThrowIfNull(configuration);

        var statuses = new Dictionary<Guid, PayPerViewPaymentStatus>();
        var client = _httpClientFactory.CreateClient(NamedClient.Default);
        var baseUrl = GetBaseUrl(configuration);

        foreach (var order in orders)
        {
            if (string.IsNullOrEmpty(order.PaymentId))
            {
                statuses[order.Id] = PayPerViewPaymentStatus.Pending;
                continue;
            }

            var url = string.Format(
                CultureInfo.InvariantCulture,
                "{0}/status/{1}",
                baseUrl,
                Uri.EscapeDataString(order.PaymentId));

            using var response = await client.GetAsync(new Uri(url, UriKind.Absolute), cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "SendCrypto status request for order {OrderId} returned {StatusCode}",
                    order.Id,
                    (int)response.StatusCode);
                statuses[order.Id] = PayPerViewPaymentStatus.Pending;
                continue;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var result = JsonSerializer.Deserialize<SendCryptoStatusResponse>(body, _jsonOptions);
            statuses[order.Id] = MapStatus(result, order);
        }

        return statuses;
    }

    private static string GetBaseUrl(PayPerViewConfiguration configuration)
        => string.IsNullOrWhiteSpace(configuration.SendCryptoBaseUrl)
            ? DefaultBaseUrl
            : configuration.SendCryptoBaseUrl.TrimEnd('/');

    private static string? BuildWebhookUrl(PayPerViewConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration.WebhookBaseUrl))
        {
            return null;
        }

        return configuration.WebhookBaseUrl.TrimEnd('/') + "/PayPerView/Webhooks/SendCrypto";
    }

    private static bool TryGetWallets(PayPerViewConfiguration configuration, out IReadOnlyList<SendCryptoWallet> wallets)
    {
        wallets = [];
        if (string.IsNullOrWhiteSpace(configuration.SendCryptoWallets))
        {
            return false;
        }

        List<SendCryptoWallet>? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<List<SendCryptoWallet>>(configuration.SendCryptoWallets, _walletJsonOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        if (parsed is null || parsed.Count == 0)
        {
            return false;
        }

        foreach (var wallet in parsed)
        {
            if (string.IsNullOrWhiteSpace(wallet.Blockchain)
                || string.IsNullOrWhiteSpace(wallet.Contract)
                || string.IsNullOrWhiteSpace(wallet.Address))
            {
                return false;
            }
        }

        wallets = parsed;
        return true;
    }

    private static PayPerViewPaymentStatus MapStatus(SendCryptoStatusResponse? response, PayPerViewOrder order)
    {
        if (response is null || !response.Ok)
        {
            return PayPerViewPaymentStatus.Pending;
        }

        if (string.Equals(response.Status, "confirmed", StringComparison.OrdinalIgnoreCase))
        {
            // Only accept a confirmation for at least the ordered amount.
            if (response.AmountOriginal.HasValue && response.AmountOriginal.Value + AmountTolerance < order.Amount)
            {
                return PayPerViewPaymentStatus.Pending;
            }

            return PayPerViewPaymentStatus.Confirmed;
        }

        if (string.Equals(response.Status, "expired", StringComparison.OrdinalIgnoreCase))
        {
            return PayPerViewPaymentStatus.Expired;
        }

        if (string.Equals(response.Status, "failed", StringComparison.OrdinalIgnoreCase))
        {
            return PayPerViewPaymentStatus.Failed;
        }

        return PayPerViewPaymentStatus.Pending;
    }
}
