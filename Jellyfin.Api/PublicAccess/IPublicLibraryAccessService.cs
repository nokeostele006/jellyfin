using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Model.Configuration;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Api.PublicAccess;

/// <summary>
/// Service deciding whether a request without a token may browse the library catalog.
/// </summary>
public interface IPublicLibraryAccessService
{
    /// <summary>
    /// Gets a value indicating whether public library access is enabled.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Gets the current configuration.
    /// </summary>
    /// <returns>The current <see cref="PublicLibraryConfiguration"/>.</returns>
    PublicLibraryConfiguration GetConfiguration();

    /// <summary>
    /// Saves a new configuration.
    /// </summary>
    /// <param name="configuration">The configuration to save.</param>
    void UpdateConfiguration(PublicLibraryConfiguration configuration);

    /// <summary>
    /// Gets the user whose library access defines the public catalog.
    /// </summary>
    /// <returns>The public user, or <c>null</c> when public access is disabled or not configured.</returns>
    User? GetPublicUser();

    /// <summary>
    /// Gets the user an anonymous catalog request should act as.
    /// </summary>
    /// <param name="request">The request to check.</param>
    /// <returns>The public user when the request may browse the catalog, otherwise <c>null</c>.</returns>
    User? TryGetPublicUser(HttpRequest request);
}
