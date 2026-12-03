using System;
using System.Threading.Tasks;
using Jellyfin.Api.Constants;
using Jellyfin.Api.Extensions;
using Jellyfin.Api.PublicAccess;
using Jellyfin.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// Blocks playback of pay-per-view items the requesting user has not paid for.
/// </summary>
/// <remarks>
/// Apply this filter to every endpoint that delivers media or playback information. It also
/// blocks anonymous playback while the public library catalog is enabled, so the catalog stays
/// view only.
/// </remarks>
public sealed class PayPerViewPlaybackFilter : IAsyncAuthorizationFilter
{
    private static readonly string[] _itemIdKeys = ["itemId", "routeItemId", "videoId"];

    private readonly IPayPerViewService _payPerViewService;
    private readonly IPublicLibraryAccessService _publicLibraryAccessService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PayPerViewPlaybackFilter"/> class.
    /// </summary>
    /// <param name="payPerViewService">Instance of the <see cref="IPayPerViewService"/> interface.</param>
    /// <param name="publicLibraryAccessService">Instance of the <see cref="IPublicLibraryAccessService"/> interface.</param>
    public PayPerViewPlaybackFilter(
        IPayPerViewService payPerViewService,
        IPublicLibraryAccessService publicLibraryAccessService)
    {
        _payPerViewService = payPerViewService;
        _publicLibraryAccessService = publicLibraryAccessService;
    }

    /// <inheritdoc />
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var itemId = GetItemId(context.RouteData.Values);
        if (!itemId.HasValue)
        {
            return Task.CompletedTask;
        }

        var principal = context.HttpContext.User;

        // Api keys are server side credentials and administrators are never billed.
        if (principal.GetIsApiKey() || principal.IsInRole(UserRoles.Administrator))
        {
            return Task.CompletedTask;
        }

        var userId = principal.GetUserId();
        var isAuthenticated = !userId.IsEmpty();

        if (_payPerViewService.RequiresPurchase(itemId.Value))
        {
            if (!isAuthenticated || !_payPerViewService.HasAccess(userId, itemId.Value))
            {
                context.Result = Forbidden(
                    "Pembayaran diperlukan",
                    "Item ini berbayar. Silakan beli terlebih dahulu untuk menonton.");
            }
        }
        else if (!isAuthenticated && _publicLibraryAccessService.IsEnabled)
        {
            // The public catalog is browse only, so the playback routes that do not require a
            // token must not hand out media to anonymous visitors.
            context.Result = Forbidden(
                "Login diperlukan",
                "Silakan login untuk memutar media.");
        }

        return Task.CompletedTask;
    }

    private static Guid? GetItemId(RouteValueDictionary routeValues)
    {
        foreach (var key in _itemIdKeys)
        {
            if (!routeValues.TryGetValue(key, out var raw) || raw is null)
            {
                continue;
            }

            if (raw is Guid guid)
            {
                return guid;
            }

            if (raw is string text && Guid.TryParse(text, out var parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static ObjectResult Forbidden(string title, string detail)
    {
        return new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = title,
            Detail = detail
        })
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
