using System.Text.Json.Serialization;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The response of the Trakteer supports endpoint.
/// </summary>
internal sealed class TrakteerSupportsResponse
{
    /// <summary>
    /// Gets or sets the response status.
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    /// <summary>
    /// Gets or sets the response status code.
    /// </summary>
    [JsonPropertyName("status_code")]
    public int StatusCode { get; set; }

    /// <summary>
    /// Gets or sets the result.
    /// </summary>
    [JsonPropertyName("result")]
    public TrakteerSupportsResult? Result { get; set; }

    /// <summary>
    /// Gets or sets the response message.
    /// </summary>
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
