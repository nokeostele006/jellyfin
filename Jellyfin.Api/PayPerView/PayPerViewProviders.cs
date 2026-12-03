namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The names of the pay-per-view payment providers.
/// </summary>
public static class PayPerViewProviders
{
    /// <summary>
    /// The Trakteer provider.
    /// </summary>
    public const string Trakteer = "trakteer";

    /// <summary>
    /// The SendCrypto provider.
    /// </summary>
    public const string SendCrypto = "sendcrypto";

    /// <summary>
    /// The pseudo provider used for access granted by an administrator.
    /// </summary>
    public const string Admin = "admin";
}
