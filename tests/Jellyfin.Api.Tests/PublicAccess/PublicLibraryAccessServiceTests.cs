using Jellyfin.Api.PublicAccess;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Jellyfin.Api.Tests.PublicAccess
{
    public class PublicLibraryAccessServiceTests
    {
        [Theory]
        [InlineData("", false)]
        [InlineData("/", false)]
        [InlineData("/Items", true)]
        [InlineData("/items", true)]
        [InlineData("/UserViews", true)]
        [InlineData("/Genres", true)]
        [InlineData("/Studios", true)]
        [InlineData("/Persons", true)]
        [InlineData("/Artists", true)]
        [InlineData("/Years", true)]
        [InlineData("/Items/Filters", true)]
        [InlineData("/Items/Filters2", true)]
        [InlineData("/Items/11111111-1111-1111-1111-111111111111", true)]
        [InlineData("/Search/Hints", true)]
        [InlineData("/Genres/Action", true)]
        [InlineData("/Years/2024", true)]
        [InlineData("/Shows/11111111-1111-1111-1111-111111111111/Seasons", true)]
        [InlineData("/Shows/11111111-1111-1111-1111-111111111111/Episodes", true)]
        [InlineData("/Users", false)]
        [InlineData("/Users/11111111-1111-1111-1111-111111111111/Items", false)]
        [InlineData("/Items/11111111-1111-1111-1111-111111111111/PlaybackInfo", false)]
        [InlineData("/Items/11111111-1111-1111-1111-111111111111/Images/Primary", false)]
        [InlineData("/Videos/11111111-1111-1111-1111-111111111111/stream", false)]
        [InlineData("/Audio/11111111-1111-1111-1111-111111111111/stream", false)]
        [InlineData("/System/Configuration", false)]
        [InlineData("/PayPerView/Orders", false)]
        [InlineData("/Search/Hints/Extra", false)]
        public void IsCatalogPathShouldOnlyMatchReadOnlyCatalogEndpoints(string path, bool expected)
        {
            Assert.Equal(expected, PublicLibraryAccessService.IsCatalogPath(new PathString(path)));
        }
    }
}
