using System.ComponentModel.DataAnnotations;
using Jellyfin.Api.Models.PublicLibraryDtos;
using Jellyfin.Api.PayPerView;
using Jellyfin.Api.PublicAccess;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Model.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Api.Controllers;

/// <summary>
/// Public library controller.
/// </summary>
/// <remarks>
/// The catalog itself is served by the regular library endpoints. When public library access is
/// enabled, anonymous requests to the read only catalog endpoints are mapped to the configured
/// public user by the authentication handler. The static page at <c>/public/index.html</c> uses
/// these endpoints.
/// </remarks>
[Route("PublicLibrary")]
[Authorize]
[Tags("PublicLibrary")]
public class PublicLibraryController : BaseJellyfinApiController
{
    private readonly IPublicLibraryAccessService _publicLibraryAccessService;
    private readonly IPayPerViewService _payPerViewService;
    private readonly IServerConfigurationManager _serverConfigurationManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="PublicLibraryController"/> class.
    /// </summary>
    /// <param name="publicLibraryAccessService">Instance of the <see cref="IPublicLibraryAccessService"/> interface.</param>
    /// <param name="payPerViewService">Instance of the <see cref="IPayPerViewService"/> interface.</param>
    /// <param name="serverConfigurationManager">Instance of the <see cref="IServerConfigurationManager"/> interface.</param>
    public PublicLibraryController(
        IPublicLibraryAccessService publicLibraryAccessService,
        IPayPerViewService payPerViewService,
        IServerConfigurationManager serverConfigurationManager)
    {
        _publicLibraryAccessService = publicLibraryAccessService;
        _payPerViewService = payPerViewService;
        _serverConfigurationManager = serverConfigurationManager;
    }

    /// <summary>
    /// Gets the public status of the library catalog.
    /// </summary>
    /// <response code="200">Status returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the status.</returns>
    [HttpGet("Status")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<PublicLibraryStatusDto> GetStatus()
    {
        var configuration = _publicLibraryAccessService.GetConfiguration();

        return Ok(new PublicLibraryStatusDto
        {
            Enabled = configuration.Enabled && _publicLibraryAccessService.GetPublicUser() is not null,
            LocalNetworkOnly = configuration.LocalNetworkOnly,
            ServerName = _serverConfigurationManager.Configuration.ServerName,
            PayPerViewEnabled = _payPerViewService.IsEnabled,
            TrakteerAvailable = _payPerViewService.IsProviderAvailable(PayPerViewProviders.Trakteer),
            SendCryptoAvailable = _payPerViewService.IsProviderAvailable(PayPerViewProviders.SendCrypto)
        });
    }

    /// <summary>
    /// Gets the public library access configuration.
    /// </summary>
    /// <response code="200">Configuration returned.</response>
    /// <returns>An <see cref="OkResult"/> containing the configuration.</returns>
    [HttpGet("Configuration")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<PublicLibraryConfigurationDto> GetConfiguration()
        => Ok(MapConfiguration(_publicLibraryAccessService.GetConfiguration()));

    /// <summary>
    /// Updates the public library access configuration.
    /// </summary>
    /// <param name="configuration">The new configuration.</param>
    /// <response code="204">Configuration updated.</response>
    /// <returns>An <see cref="ActionResult"/>.</returns>
    [HttpPost("Configuration")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public ActionResult UpdateConfiguration([FromBody, Required] PublicLibraryConfigurationDto configuration)
    {
        _publicLibraryAccessService.UpdateConfiguration(MapConfiguration(configuration));
        return NoContent();
    }

    private static PublicLibraryConfigurationDto MapConfiguration(PublicLibraryConfiguration configuration)
    {
        return new PublicLibraryConfigurationDto
        {
            Enabled = configuration.Enabled,
            LocalNetworkOnly = configuration.LocalNetworkOnly,
            UserId = configuration.UserId
        };
    }

    private static PublicLibraryConfiguration MapConfiguration(PublicLibraryConfigurationDto dto)
    {
        return new PublicLibraryConfiguration
        {
            Enabled = dto.Enabled,
            LocalNetworkOnly = dto.LocalNetworkOnly,
            UserId = dto.UserId
        };
    }
}
