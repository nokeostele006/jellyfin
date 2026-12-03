using System.Collections.Generic;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Model.Configuration;

namespace Jellyfin.Server.Configuration;

/// <summary>
/// A configuration factory for <see cref="PublicLibraryConfiguration"/> and <see cref="PayPerViewConfiguration"/>.
/// </summary>
public class PublicAccessConfigurationFactory : IConfigurationFactory
{
    /// <inheritdoc />
    public IEnumerable<ConfigurationStore> GetConfigurations()
    {
        return new[]
        {
            new ConfigurationStore
            {
                ConfigurationType = typeof(PublicLibraryConfiguration),
                Key = "publiclibrary"
            },
            new ConfigurationStore
            {
                ConfigurationType = typeof(PayPerViewConfiguration),
                Key = "payperview"
            }
        };
    }
}
