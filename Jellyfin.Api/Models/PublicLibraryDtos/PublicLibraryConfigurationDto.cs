namespace Jellyfin.Api.Models.PublicLibraryDtos;

/// <summary>
/// The public library access configuration. Only administrators may read or write it.
/// </summary>
public class PublicLibraryConfigurationDto
{
    /// <summary>
    /// Gets or sets a value indicating whether anonymous visitors may browse the library catalog.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether public library access is restricted to the local network.
    /// </summary>
    public bool LocalNetworkOnly { get; set; } = true;

    /// <summary>
    /// Gets or sets the id of the user whose library access defines the public catalog.
    /// </summary>
    public string UserId { get; set; } = string.Empty;
}
