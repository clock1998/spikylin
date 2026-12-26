using Spikylin.Features.Shared;

namespace Spikylin.Tests.Shared;

public class HelperTests
{
    [Theory]
    [InlineData("https://static.spikylin.com", "gallery/a.jpg", "https://static.spikylin.com/gallery/a.jpg")]
    [InlineData("https://static.spikylin.com/", "gallery/a.jpg", "https://static.spikylin.com/gallery/a.jpg")]
    [InlineData("https://static.spikylin.com", "gallery/my photo #1.jpg", "https://static.spikylin.com/gallery/my%20photo%20%231.jpg")]
    public void BuildUri_EscapesEachKeySegment(string baseUrl, string key, string expected)
    {
        Assert.Equal(expected, Helper.BuildUri(baseUrl, key).AbsoluteUri);
    }

    [Theory]
    [InlineData("gallery/a.jpg", true)]
    [InlineData("gallery/a.JPEG", true)]
    [InlineData("gallery/a.png", true)]
    [InlineData("gallery/a.webp", true)]
    [InlineData("gallery/a.avif", true)]
    [InlineData("gallery/a.gif", true)]
    [InlineData("gallery/a.txt", false)]
    [InlineData("gallery/", false)]
    [InlineData("gallery/jpg", false)]
    public void IsImage_RecognizesSupportedExtensions(string key, bool expected)
    {
        Assert.Equal(expected, Helper.IsImage(key));
    }

    [Theory]
    [InlineData("gallery/a.jpg", "gallery-thumbnail/a.webp")]
    [InlineData("gallery/events/a.jpeg", "gallery-thumbnail/events/a.webp")]
    [InlineData("gallery/my photo #1.PNG", "gallery-thumbnail/my photo #1.webp")]
    public void BuildThumbnailKey_PlacesThumbnailsUnderGalleryThumbnail(string sourceKey, string expected)
    {
        Assert.Equal(expected, Helper.BuildThumbnailKey(sourceKey));
    }

    [Fact]
    public void BuildThumbnailKey_RejectsKeyOutsideGallery()
    {
        Assert.Throws<ArgumentException>(() => Helper.BuildThumbnailKey("other/a.jpg"));
    }
}
