using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Jellyfin.Api.Constants;
using Jellyfin.Api.Extensions;
using Jellyfin.Api.ModelBinders;
using Jellyfin.Api.Models.PayPerViewDtos;
using Jellyfin.Api.PayPerView;
using Jellyfin.Extensions;
using MediaBrowser.Common.Api;
using MediaBrowser.Model.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Api.Controllers;

/// <summary>
/// Pay-per-view controller.
/// </summary>
[Route("PayPerView")]
[Authorize]
[Tags("PayPerView")]
public class PayPerViewController : BaseJellyfinApiController
{
    private const int MaxItemInfoCount = 200;
    private const long MaxWebhookBodyBytes = 65536;

    private readonly IPayPerViewService _payPerViewService;
    private readonly ILogger<PayPerViewController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PayPerViewController"/> class.
    /// </summary>
    /// <param name="payPerViewService">Instance of the <see cref="IPayPerViewService"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{PayPerViewController}"/> interface.</param>
    public PayPerViewController(
        IPayPerViewService payPerViewService,
        ILogger<PayPerViewController> logger)
    {
        _payPerViewService = payPerViewService;
        _logger = logger;
    }

    /// <summary>
    /// Gets pay-per-view information about an item.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <response code="200">Item information returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the item information.</returns>
    [HttpGet("Items/{itemId}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<PayPerViewItemInfoDto> GetItemInfo([FromRoute, Required] Guid itemId)
        => Ok(MapItemInfo(itemId, User.GetUserId()));

    /// <summary>
    /// Gets pay-per-view information about several items.
    /// </summary>
    /// <param name="ids">The item ids, comma delimited.</param>
    /// <response code="200">Item information returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the item information.</returns>
    [HttpGet("Items")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PayPerViewItemInfoDto>> GetItemInfos(
        [FromQuery, Required, ModelBinder(typeof(CommaDelimitedCollectionModelBinder))] Guid[] ids)
    {
        var userId = User.GetUserId();
        var list = new List<PayPerViewItemInfoDto>(Math.Min(ids.Length, MaxItemInfoCount));
        foreach (var itemId in ids.Take(MaxItemInfoCount))
        {
            list.Add(MapItemInfo(itemId, userId));
        }

        IReadOnlyList<PayPerViewItemInfoDto> infos = list;
        return Ok(infos);
    }

    /// <summary>
    /// Creates an order for a pay-per-view item.
    /// </summary>
    /// <param name="request">The order request.</param>
    /// <response code="201">Order created.</response>
    /// <response code="400">The order could not be created.</response>
    /// <response code="502">The payment provider could not be reached.</response>
    /// <returns>An <see cref="ActionResult"/> containing the order.</returns>
    [HttpPost("Orders")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<PayPerViewOrderDto>> CreateOrder([FromBody, Required] CreatePayPerViewOrderRequest request)
    {
        var userId = User.GetUserId();
        if (userId.IsEmpty())
        {
            return Unauthorized();
        }

        try
        {
            var order = await _payPerViewService
                .CreateOrderAsync(userId, request.ItemId, request.Provider, request.Rental, HttpContext.RequestAborted)
                .ConfigureAwait(false);

            return StatusCode(StatusCodes.Status201Created, Map(order));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to create a pay-per-view order using {Provider}", request.Provider);
            return StatusCode(StatusCodes.Status502BadGateway, "Gagal menghubungi penyedia pembayaran.");
        }
    }

    /// <summary>
    /// Gets the orders of the current user.
    /// </summary>
    /// <response code="200">Orders returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the orders.</returns>
    [HttpGet("Orders")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PayPerViewOrderDto>> GetMyOrders()
    {
        var userId = User.GetUserId();
        if (userId.IsEmpty())
        {
            return Unauthorized();
        }

        return Ok(Map(_payPerViewService.GetOrders(userId)));
    }

    /// <summary>
    /// Gets an order and refreshes its status at the payment provider.
    /// </summary>
    /// <param name="orderId">The order id.</param>
    /// <response code="200">Order returned.</response>
    /// <response code="404">Order not found.</response>
    /// <returns>An <see cref="ActionResult"/> containing the order.</returns>
    [HttpGet("Orders/{orderId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PayPerViewOrderDto>> GetOrder([FromRoute, Required] Guid orderId)
    {
        var order = await _payPerViewService
            .GetOrderAsync(orderId, User.GetUserId(), User.IsInRole(UserRoles.Administrator), HttpContext.RequestAborted)
            .ConfigureAwait(false);

        if (order is null)
        {
            return NotFound();
        }

        return Ok(Map(order));
    }

    /// <summary>
    /// Handles a Trakteer webhook.
    /// </summary>
    /// <remarks>
    /// The payload is not trusted. A valid <c>X-Webhook-Token</c> only triggers a fresh read of the
    /// Trakteer supports API, which is what actually confirms an order.
    /// </remarks>
    /// <response code="200">Webhook accepted.</response>
    /// <response code="401">The webhook token is invalid.</response>
    /// <response code="404">Trakteer webhooks are not configured.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpPost("Webhooks/Trakteer")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> TrakteerWebhook()
    {
        var configuration = _payPerViewService.GetConfiguration();
        if (!configuration.Enabled || string.IsNullOrEmpty(configuration.TrakteerWebhookToken))
        {
            return NotFound();
        }

        var token = Request.Headers["X-Webhook-Token"].ToString();
        if (!TokensMatch(token, configuration.TrakteerWebhookToken))
        {
            return Unauthorized();
        }

        try
        {
            var paid = await _payPerViewService.ReconcileTrakteerAsync(HttpContext.RequestAborted).ConfigureAwait(false);
            _logger.LogInformation("Trakteer webhook confirmed {Count} orders", paid);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or JsonException or TaskCanceledException)
        {
            // Trakteer disables a webhook after three failed deliveries, so always acknowledge.
            // The order status endpoint retries the same check when the buyer polls.
            _logger.LogWarning(ex, "Failed to reconcile Trakteer orders from a webhook");
        }

        return Ok();
    }

    /// <summary>
    /// Handles a SendCrypto webhook.
    /// </summary>
    /// <remarks>
    /// The payload is not trusted. The payment id is looked up again through the SendCrypto status
    /// endpoint, which is what actually confirms an order.
    /// </remarks>
    /// <response code="200">Webhook accepted.</response>
    /// <response code="400">The payload is invalid.</response>
    /// <response code="502">The payment could not be verified.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpPost("Webhooks/SendCrypto")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult> SendCryptoWebhook()
    {
        if (Request.ContentLength is > MaxWebhookBodyBytes)
        {
            return BadRequest();
        }

        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var raw = await reader.ReadToEndAsync(HttpContext.RequestAborted).ConfigureAwait(false);

        string? paymentId;
        try
        {
            using var document = JsonDocument.Parse(raw);
            paymentId = document.RootElement.TryGetProperty("payment_id", out var element)
                && element.ValueKind == JsonValueKind.String
                    ? element.GetString()
                    : null;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Received an invalid SendCrypto webhook payload");
            return BadRequest();
        }

        if (string.IsNullOrEmpty(paymentId))
        {
            return BadRequest();
        }

        try
        {
            await _payPerViewService.HandleSendCryptoWebhookAsync(paymentId, HttpContext.RequestAborted).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Failed to verify the SendCrypto payment {PaymentId}", paymentId);
            return StatusCode(StatusCodes.Status502BadGateway);
        }

        return Ok();
    }

    /// <summary>
    /// Gets the pay-per-view configuration.
    /// </summary>
    /// <response code="200">Configuration returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the configuration.</returns>
    [HttpGet("Configuration")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<PayPerViewConfigurationDto> GetConfiguration()
        => Ok(MapConfiguration(_payPerViewService.GetConfiguration()));

    /// <summary>
    /// Updates the pay-per-view configuration.
    /// </summary>
    /// <param name="configuration">The new configuration.</param>
    /// <response code="204">Configuration updated.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpPost("Configuration")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public ActionResult UpdateConfiguration([FromBody, Required] PayPerViewConfigurationDto configuration)
    {
        _payPerViewService.UpdateConfiguration(MapConfiguration(configuration));
        return NoContent();
    }

    /// <summary>
    /// Gets all pay-per-view prices.
    /// </summary>
    /// <response code="200">Prices returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the prices.</returns>
    [HttpGet("Prices")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PayPerViewItemPrice>> GetPrices()
        => Ok(_payPerViewService.GetPrices());

    /// <summary>
    /// Adds or replaces the pay-per-view price of an item.
    /// </summary>
    /// <param name="request">The price request.</param>
    /// <response code="204">Price saved.</response>
    /// <response code="400">The price is invalid.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpPost("Prices")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult SetPrice([FromBody, Required] SetPayPerViewPriceRequest request)
    {
        try
        {
            _payPerViewService.SetPrice(new PayPerViewItemPrice
            {
                ItemId = request.ItemId,
                PriceIdr = request.PriceIdr,
                PriceUsdt = request.PriceUsdt,
                RentalPriceIdr = request.RentalPriceIdr,
                RentalPriceUsdt = request.RentalPriceUsdt,
                RentalDays = request.RentalDays,
                Enabled = request.Enabled
            });
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return BadRequest(ex.Message);
        }

        return NoContent();
    }

    /// <summary>
    /// Removes the pay-per-view price of an item.
    /// </summary>
    /// <param name="itemId">The item id.</param>
    /// <response code="204">Price removed.</response>
    /// <response code="404">The item has no price.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpDelete("Prices/{itemId}")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult RemovePrice([FromRoute, Required] Guid itemId)
    {
        if (!_payPerViewService.RemovePrice(itemId))
        {
            return NotFound();
        }

        return NoContent();
    }

    /// <summary>
    /// Gets orders, optionally filtered by user.
    /// </summary>
    /// <param name="userId">The user id to filter by.</param>
    /// <response code="200">Orders returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the orders.</returns>
    [HttpGet("Purchases")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<PayPerViewOrderDto>> GetPurchases([FromQuery] Guid? userId)
        => Ok(Map(_payPerViewService.GetOrders(userId)));

    /// <summary>
    /// Grants a user access to a pay-per-view item without a payment.
    /// </summary>
    /// <param name="request">The grant request.</param>
    /// <response code="200">Access granted.</response>
    /// <response code="400">The item is not pay-per-view.</response>
    /// <returns>An <see cref="ActionResult"/> containing the order.</returns>
    [HttpPost("Grant")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<PayPerViewOrderDto> GrantAccess([FromBody, Required] GrantPayPerViewAccessRequest request)
    {
        try
        {
            return Ok(Map(_payPerViewService.GrantAccess(request.UserId, request.ItemId, request.RentalDays)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Removes an order, revoking the access it granted.
    /// </summary>
    /// <param name="orderId">The order id.</param>
    /// <response code="204">Order removed.</response>
    /// <response code="404">Order not found.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpDelete("Orders/{orderId}")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult RevokeOrder([FromRoute, Required] Guid orderId)
    {
        if (!_payPerViewService.RevokeOrder(orderId))
        {
            return NotFound();
        }

        return NoContent();
    }

    private PayPerViewItemInfoDto MapItemInfo(Guid itemId, Guid userId)
    {
        var price = _payPerViewService.GetPrice(itemId);

        return new PayPerViewItemInfoDto
        {
            ItemId = itemId,
            PriceItemId = price?.ItemId,
            Enabled = _payPerViewService.IsEnabled,
            RequiresPurchase = price is not null,
            PriceIdr = price?.PriceIdr ?? 0,
            PriceUsdt = price?.PriceUsdt ?? 0,
            RentalPriceIdr = price?.RentalPriceIdr ?? 0,
            RentalPriceUsdt = price?.RentalPriceUsdt ?? 0,
            RentalDays = price?.RentalDays ?? 0,
            HasAccess = price is null || (!userId.IsEmpty() && _payPerViewService.HasAccess(userId, itemId)),
            TrakteerAvailable = _payPerViewService.IsProviderAvailable(PayPerViewProviders.Trakteer),
            SendCryptoAvailable = _payPerViewService.IsProviderAvailable(PayPerViewProviders.SendCrypto)
        };
    }

    private static bool TokensMatch(string provided, string expected)
    {
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }

    private static IReadOnlyList<PayPerViewOrderDto> Map(IReadOnlyList<PayPerViewOrder> orders)
    {
        var dtos = new List<PayPerViewOrderDto>(orders.Count);
        foreach (var order in orders)
        {
            dtos.Add(Map(order));
        }

        return dtos;
    }

    private static PayPerViewOrderDto Map(PayPerViewOrder order)
    {
        return new PayPerViewOrderDto
        {
            Id = order.Id,
            ItemId = order.ItemId,
            UserId = order.UserId,
            Provider = order.Provider,
            Reference = order.Reference,
            Amount = order.Amount,
            Currency = order.Currency,
            RentalDays = order.RentalDays,
            Status = order.Status,
            PaymentId = order.PaymentId,
            PaymentLink = order.PaymentLink,
            Instructions = order.Instructions,
            CreatedAtUtc = order.CreatedAtUtc,
            ExpiresAtUtc = order.ExpiresAtUtc,
            PaidAtUtc = order.PaidAtUtc,
            AccessExpiresAtUtc = order.AccessExpiresAtUtc
        };
    }

    private static PayPerViewConfigurationDto MapConfiguration(PayPerViewConfiguration configuration)
    {
        return new PayPerViewConfigurationDto
        {
            Enabled = configuration.Enabled,
            OrderExpiryMinutes = configuration.OrderExpiryMinutes,
            WebhookBaseUrl = configuration.WebhookBaseUrl,
            TrakteerEnabled = configuration.TrakteerEnabled,
            TrakteerApiKey = configuration.TrakteerApiKey,
            TrakteerWebhookToken = configuration.TrakteerWebhookToken,
            TrakteerPageUrl = configuration.TrakteerPageUrl,
            TrakteerApiBaseUrl = configuration.TrakteerApiBaseUrl,
            TrakteerPaidStatuses = configuration.TrakteerPaidStatuses,
            SendCryptoEnabled = configuration.SendCryptoEnabled,
            SendCryptoBaseUrl = configuration.SendCryptoBaseUrl,
            SendCryptoWallets = configuration.SendCryptoWallets
        };
    }

    private static PayPerViewConfiguration MapConfiguration(PayPerViewConfigurationDto dto)
    {
        return new PayPerViewConfiguration
        {
            Enabled = dto.Enabled,
            OrderExpiryMinutes = dto.OrderExpiryMinutes,
            WebhookBaseUrl = dto.WebhookBaseUrl,
            TrakteerEnabled = dto.TrakteerEnabled,
            TrakteerApiKey = dto.TrakteerApiKey,
            TrakteerWebhookToken = dto.TrakteerWebhookToken,
            TrakteerPageUrl = dto.TrakteerPageUrl,
            TrakteerApiBaseUrl = dto.TrakteerApiBaseUrl,
            TrakteerPaidStatuses = dto.TrakteerPaidStatuses,
            SendCryptoEnabled = dto.SendCryptoEnabled,
            SendCryptoBaseUrl = dto.SendCryptoBaseUrl,
            SendCryptoWallets = dto.SendCryptoWallets
        };
    }
}
