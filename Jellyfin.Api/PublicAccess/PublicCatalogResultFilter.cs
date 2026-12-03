using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Jellyfin.Api.Constants;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Api.PublicAccess;

/// <summary>
/// Removes server side details from catalog responses returned to anonymous visitors.
/// </summary>
/// <remarks>
/// Requests without a token are mapped to the configured public user, so the regular catalog
/// endpoints answer them exactly as they would answer that user. File system paths and media
/// source details must not be part of a public catalog, so they are stripped here.
/// </remarks>
public sealed class PublicCatalogResultFilter : IAsyncResultFilter
{
    /// <inheritdoc />
    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (context.HttpContext.User.HasClaim(InternalClaimTypes.IsPublicCatalog, bool.TrueString)
            && context.Result is ObjectResult { Value: not null } objectResult)
        {
            Redact(objectResult.Value);
        }

        return next();
    }

    private static void Redact(object value)
    {
        switch (value)
        {
            case BaseItemDto dto:
                Redact(dto);
                break;
            case QueryResult<BaseItemDto> result:
                foreach (var dto in result.Items)
                {
                    Redact(dto);
                }

                break;
            case IEnumerable<BaseItemDto> dtos:
                foreach (var dto in dtos)
                {
                    Redact(dto);
                }

                break;
        }
    }

    private static void Redact(BaseItemDto dto)
    {
        dto.Path = null;
        dto.MediaSources = null;
        dto.MediaStreams = null;
    }
}
