using System.Text.Json.Serialization;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// A SendCrypto merchant wallet.
/// </summary>
internal sealed class SendCryptoWallet
{
    /// <summary>
    /// Gets or sets the blockchain, for example <c>tron</c>.
    /// </summary>
    [JsonPropertyName("blockchain")]
    public string Blockchain { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the token symbol, for example <c>usdt</c>.
    /// </summary>
    [JsonPropertyName("contract")]
    public string Contract { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the wallet address.
    /// </summary>
    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;
}
