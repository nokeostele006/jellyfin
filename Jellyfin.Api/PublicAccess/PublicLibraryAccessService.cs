using System;
using System.Globalization;
using System.IO;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Api.PublicAccess;

/// <summary>
/// Default <see cref="IPublicLibraryAccessService"/> implementation.
/// </summary>
public sealed class PublicLibraryAccessService : IPublicLibraryAccessService
{
    /// <summary>
    /// The key of the named configuration store.
    /// </summary>
    public const string ConfigurationKey = "publiclibrary";

    private readonly IConfigurationManager _configurationManager;
    private readonly IUserManager _userManager;
    private readonly INetworkManager _networkManager;
    private readonly ILogger<PublicLibraryAccessService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PublicLibraryAccessService"/> class.
    /// </summary>
    /// <param name="configurationManager">Instance of the <see cref="IConfigurationManager"/> interface.</param>
    /// <param name="userManager">Instance of the <see cref="IUserManager"/> interface.</param>
    /// <param name="networkManager">Instance of the <see cref="INetworkManager"/> interface.</param>
    /// <param name="logger">Instance of the <see cref="ILogger{PublicLibraryAccessService}"/> interface.</param>
    public PublicLibraryAccessService(
        IConfigurationManager configurationManager,
        IUserManager userManager,
        INetworkManager networkManager,
        ILogger<PublicLibraryAccessService> logger)
    {
        _configurationManager = configurationManager;
        _userManager = userManager;
        _networkManager = networkManager;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsEnabled => GetConfiguration().Enabled;

    /// <inheritdoc />
    public PublicLibraryConfiguration GetConfiguration()
    {
        try
        {
            return _configurationManager.GetConfiguration<PublicLibraryConfiguration>(ConfigurationKey)
                   ?? new PublicLibraryConfiguration();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ResourceNotFoundException)
        {
            // Never let a configuration problem break authentication for every request.
            _logger.LogError(ex, "Failed to load the public library configuration");
            return new PublicLibraryConfiguration();
        }
    }

    /// <inheritdoc />
    public void UpdateConfiguration(PublicLibraryConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _configurationManager.SaveConfiguration(ConfigurationKey, configuration);
    }

    /// <inheritdoc />
    public User? GetPublicUser()
    {
        var configuration = GetConfiguration();
        if (!configuration.Enabled)
        {
            return null;
        }

        if (!Guid.TryParse(configuration.UserId, out var userId))
        {
            return null;
        }

        var user = _userManager.GetUserById(userId);
        if (user is null || user.HasPermission(PermissionKind.IsDisabled))
        {
            return null;
        }

        return user;
    }

    /// <inheritdoc />
    public User? TryGetPublicUser(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var configuration = GetConfiguration();
        if (!configuration.Enabled)
        {
            return null;
        }

        // The catalog is read only, so only safe methods are ever mapped to the public user.
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            return null;
        }

        if (!IsCatalogPath(request.Path))
        {
            return null;
        }

        if (configuration.LocalNetworkOnly
            && !_networkManager.IsInLocalNetwork(request.HttpContext.GetNormalizedRemoteIP()))
        {
            return null;
        }

        if (!Guid.TryParse(configuration.UserId, out var userId))
        {
            _logger.LogWarning("Public library access is enabled but no valid user id is configured");
            return null;
        }

        var user = _userManager.GetUserById(userId);
        if (user is null)
        {
            _logger.LogWarning("Public library access is enabled but the configured user does not exist");
            return null;
        }

        if (user.HasPermission(PermissionKind.IsDisabled))
        {
            return null;
        }

        return user;
    }

    /// <summary>
    /// Checks whether a request path is one of the read only catalog endpoints.
    /// </summary>
    /// <param name="path">The request path, relative to the server base url.</param>
    /// <returns><c>true</c> when the path is a catalog endpoint.</returns>
    internal static bool IsCatalogPath(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        var segments = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length switch
        {
            1 => IsCatalogRoot(segments[0]),
            2 => IsCatalogChild(segments[0], segments[1]),
            3 => IsCatalogGrandchild(segments[0], segments[1], segments[2]),
            _ => false
        };
    }

    private static bool IsCatalogRoot(string segment)
        => segment.Equals("Items", StringComparison.OrdinalIgnoreCase)
           || segment.Equals("UserViews", StringComparison.OrdinalIgnoreCase)
           || segment.Equals("Genres", StringComparison.OrdinalIgnoreCase)
           || segment.Equals("Studios", StringComparison.OrdinalIgnoreCase)
           || segment.Equals("Persons", StringComparison.OrdinalIgnoreCase)
           || segment.Equals("Artists", StringComparison.OrdinalIgnoreCase)
           || segment.Equals("Years", StringComparison.OrdinalIgnoreCase);

    private static bool IsCatalogChild(string first, string second)
    {
        if (first.Equals("Items", StringComparison.OrdinalIgnoreCase))
        {
            // Items/{itemId} is the item detail endpoint, Items/Filters the filter lists.
            return second.Equals("Filters", StringComparison.OrdinalIgnoreCase)
                   || second.Equals("Filters2", StringComparison.OrdinalIgnoreCase)
                   || Guid.TryParse(second, out _);
        }

        if (first.Equals("Search", StringComparison.OrdinalIgnoreCase))
        {
            return second.Equals("Hints", StringComparison.OrdinalIgnoreCase);
        }

        if (first.Equals("Genres", StringComparison.OrdinalIgnoreCase)
            || first.Equals("Studios", StringComparison.OrdinalIgnoreCase)
            || first.Equals("Persons", StringComparison.OrdinalIgnoreCase)
            || first.Equals("Artists", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (first.Equals("Years", StringComparison.OrdinalIgnoreCase))
        {
            return int.TryParse(second, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
        }

        return false;
    }

    private static bool IsCatalogGrandchild(string first, string second, string third)
    {
        if (!first.Equals("Shows", StringComparison.OrdinalIgnoreCase) || !Guid.TryParse(second, out _))
        {
            return false;
        }

        return third.Equals("Episodes", StringComparison.OrdinalIgnoreCase)
               || third.Equals("Seasons", StringComparison.OrdinalIgnoreCase);
    }
}
