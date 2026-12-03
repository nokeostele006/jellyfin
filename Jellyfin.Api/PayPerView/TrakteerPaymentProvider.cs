using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Extensions.Json;
using MediaBrowser.Common.Net;
using MediaBrowser.Model.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// Payment provider matching Trakteer supports to orders.
/// </summary>
/// <remarks>
/// Trakteer has no endpoint to create a payment, so the buyer sends a support on the configured
/// Trakteer page and quotes the order reference. A support is only trusted after it is read back
/// from the Trakteer API, never from a webhook payload alone.
/// </remarks>
public sealed class TrakteerPaymentProvider : IPayPerViewPaymentProvider
{
    private const string DefaultApiBaseUrl = "https://api.trakteer.id/v1/public";
    private const int SupportsLimit = 50;

    private static readonly JsonSerializerOptions _jsonOptions = new(JsonDefaults.Options);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TrakteerPaymentProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrakteerPaymentProvider"/> class.
    /// </summary>
    /// <param name="httpClientFactory">Instance of the <see cref="IHttpClientFactory"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{TrakteerPaymentProvider}"/> interface.</param>
    public TrakteerPaymentProvider(
        IHttpClientFactory httpClientFactory,
        ILogger<TrakteerPaymentProvider> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => PayPerViewProviders.Trakteer;

    /// <inheritdoc />
    public bool IsAvailable(PayPerViewConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.TrakteerEnabled
               && !string.IsNullOrWhiteSpace(configuration.TrakteerApiKey)
               && !string.IsNullOrWhiteSpace(configuration.TrakteerPageUrl);
    }

    /// <inheritdoc />
    public Task<PayPerViewPaymentResult> CreatePaymentAsync(
        PayPerViewOrder order,
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(configuration);

        var instructions = string.Format(
            CultureInfo.GetCultureInfo("id-ID"),
            "Kirim dukungan minimal Rp {0:N0} melalui Trakteer dan cantumkan kode {1} pada pesan dukungan.",
            order.Amount,
            order.Reference);

        return Task.FromResult(new PayPerViewPaymentResult
        {
            PaymentLink = configuration.TrakteerPageUrl,
            Instructions = instructions
        });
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
        if (orders.Count == 0)
        {
            return statuses;
        }

        var supports = await GetRecentSupportsAsync(configuration, cancellationToken).ConfigureAwait(false);
        var paidStatuses = GetPaidStatuses(configuration);

        foreach (var order in orders)
        {
            var status = PayPerViewPaymentStatus.Pending;
            foreach (var support in supports)
            {
                if (IsMatch(support, order, paidStatuses))
                {
                    status = PayPerViewPaymentStatus.Confirmed;
                    _logger.LogInformation("Matched a Trakteer support to order {OrderId}", order.Id);
                    break;
                }
            }

            statuses[order.Id] = status;
        }

        return statuses;
    }

    private static bool IsMatch(TrakteerSupport support, PayPerViewOrder order, HashSet<string> paidStatuses)
    {
        if (support.Status is null || !paidStatuses.Contains(support.Status))
        {
            return false;
        }

        if (!support.Amount.HasValue || support.Amount.Value < order.Amount)
        {
            return false;
        }

        if (string.Equals(support.OrderId, order.Reference, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return support.SupportMessage is not null
               && support.SupportMessage.Contains(order.Reference, StringComparison.OrdinalIgnoreCase);
    }

    private static HashSet<string> GetPaidStatuses(PayPerViewConfiguration configuration)
    {
        var statuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(configuration.TrakteerPaidStatuses))
        {
            return statuses;
        }

        foreach (var status in configuration.TrakteerPaidStatuses.Split(','))
        {
            var trimmed = status.Trim();
            if (trimmed.Length > 0)
            {
                statuses.Add(trimmed);
            }
        }

        return statuses;
    }

    private async Task<IReadOnlyList<TrakteerSupport>> GetRecentSupportsAsync(
        PayPerViewConfiguration configuration,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.TrakteerApiKey))
        {
            throw new InvalidOperationException("Trakteer API key is not configured.");
        }

        var baseUrl = string.IsNullOrWhiteSpace(configuration.TrakteerApiBaseUrl)
            ? DefaultApiBaseUrl
            : configuration.TrakteerApiBaseUrl.TrimEnd('/');

        var url = string.Format(
            CultureInfo.InvariantCulture,
            "{0}/supports?limit={1}&page=1&include=payment_method,order_id,supporter_email",
            baseUrl,
            SupportsLimit);

        var client = _httpClientFactory.CreateClient(NamedClient.Default);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, UriKind.Absolute));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
        request.Headers.TryAddWithoutValidation("X-Requested-With", "XMLHttpRequest");
        request.Headers.TryAddWithoutValidation("key", configuration.TrakteerApiKey);

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var result = JsonSerializer.Deserialize<TrakteerSupportsResponse>(body, _jsonOptions);
        if (result is null || !string.Equals(result.Status, "success", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Trakteer API returned an unexpected response.");
        }

        return result.Result?.Data ?? [];
    }
}
