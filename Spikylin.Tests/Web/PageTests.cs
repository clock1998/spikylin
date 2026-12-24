using Microsoft.AspNetCore.Mvc.Testing;
using Spikylin.Features.Gallery.Dto;
using System.Net;

namespace Spikylin.Tests.Web;

public class PageTests(SpikylinFactory factory) : IClassFixture<SpikylinFactory>
{
    private HttpClient CreateClient(bool followRedirects = true) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = followRedirects,
            BaseAddress = new Uri("https://localhost"),
        });

    [Theory]
    [InlineData("/")]
    [InlineData("/Blog")]
    [InlineData("/About")]
    [InlineData("/Gallery")]
    public async Task MainPages_ReturnSuccess(string url)
    {
        var response = await CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Layout_RendersSingleCultureSwitcherAndLanguage()
    {
        var html = await CreateClient().GetStringAsync("/");

        Assert.Contains("<html lang=\"en\"", html);
        Assert.Equal(1, CountOccurrences(html, "name=\"culture\""));
    }

    [Fact]
    public async Task Post_ExistingPost_ReturnsContent()
    {
        var response = await CreateClient().GetAsync("/Post/my-blog");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<article", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/Post/does-not-exist")]
    [InlineData("/Post/..%2Fappsettings")]
    [InlineData("/Post/..%5Cappsettings")]
    [InlineData("/Post/my-blog..fr")]
    public async Task Post_UnknownOrUnsafeName_ReturnsNotFound(string url)
    {
        var response = await CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_QueryStringCannotInjectContent()
    {
        const string marker = "XSS-MARKER-12345";

        var response = await CreateClient().GetAsync(
            $"/Post/my-blog?Post.Markdown.Html=<script>{marker}</script>&Post.Markdown.Meta.Title={marker}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain($"<script>{marker}", html);
        Assert.DoesNotContain($"<title>{marker}", html);
        Assert.DoesNotContain($"<h1>{marker}", html);
    }

    [Fact]
    public async Task Post_QueryStringCannotInjectContentForMissingPost()
    {
        const string marker = "XSS-MARKER-67890";

        var response = await CreateClient().GetAsync($"/Post/does-not-exist?Post.Markdown.Html={marker}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(marker, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Culture_SetsCookieAndRedirectsToLocalUrl()
    {
        var response = await CreateClient(followRedirects: false).GetAsync("/Culture?handler=Set&culture=fr&returnUrl=/Blog");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Blog", response.Headers.Location?.OriginalString);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Culture=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Culture_ExternalReturnUrl_RedirectsToHome()
    {
        var response = await CreateClient(followRedirects: false)
            .GetAsync("/Culture?handler=Set&culture=fr&returnUrl=https://evil.example/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Gallery_RendersThumbnailsFromService()
    {
        factory.Thumbnails =
        [
            new PhotoThumbnail(
                "gallery-thumbnail/sunset.webp",
                new Uri("https://static.example/gallery-thumbnail/sunset.webp"),
                new PhotoMetadata("Cam", "2024-05-06 07:08:09", null, null, null, null,
                    "https://static.example/gallery/sunset.jpg")),
        ];

        try
        {
            var html = await CreateClient().GetStringAsync("/Gallery");

            Assert.Contains("https://static.example/gallery-thumbnail/sunset.webp", html);
        }
        finally
        {
            factory.Thumbnails = [];
        }
    }

    [Fact]
    public async Task Gallery_WithoutThumbnails_ShowsEmptyMessage()
    {
        var html = await CreateClient().GetStringAsync("/Gallery");

        Assert.Contains("No photographs are available yet.", html);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
