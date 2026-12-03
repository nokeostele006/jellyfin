namespace Jellyfin.Api.Models.PublicLibraryDtos;

/// <summary>
/// The public status of the library catalog.
/// </summary>
public class PublicLibraryStatusDto
{
    /// <summary>
    /// Gets or sets a value indicating whether the catalog can be browsed without logging in.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the catalog is restricted to the local network.
    /// </summary>
    public bool LocalNetworkOnly { get; set; }

    /// <summary>
    /// Gets or sets the server name.
    /// </summary>
    public string ServerName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether pay-per-view is enabled.
    /// </summary>
    public bool PayPerViewEnabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Trakteer can be used.
    /// </summary>
    public bool TrakteerAvailable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether SendCrypto can be used.
    /// </summary>
    public bool SendCryptoAvailable { get; set; }
}
