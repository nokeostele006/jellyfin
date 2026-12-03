using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Jellyfin.Api.PayPerView;

/// <summary>
/// The result of the Trakteer supports endpoint.
/// </summary>
internal sealed class TrakteerSupportsResult
{
    /// <summary>
    /// Gets or sets the supports.
    /// </summary>
    [JsonPropertyName("data")]
    public List<TrakteerSupport>? Data { get; set; }
}
