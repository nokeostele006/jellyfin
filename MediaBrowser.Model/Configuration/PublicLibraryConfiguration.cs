namespace MediaBrowser.Model.Configuration;

/// <summary>
/// Configuration for browsing the library catalog without logging in.
/// </summary>
public class PublicLibraryConfiguration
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
