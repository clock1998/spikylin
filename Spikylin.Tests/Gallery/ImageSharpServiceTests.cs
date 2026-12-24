using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using Spikylin.Features.Gallery.Services;

namespace Spikylin.Tests.Gallery;

public class ImageSharpServiceTests
{
    private readonly ImageSharpService service = new();

    [Fact]
    public async Task CreateThumbnailAsync_ProducesSquareWebpAndEmptyMetadataWithoutExif()
    {
        await using var source = await CreateJpegAsync(1200, 800, exif: null);

        var result = await service.CreateThumbnailAsync(source, CancellationToken.None);

        Assert.Equal("image/webp", result.ContentType);
        var info = Image.Identify(result.Content);
        Assert.Equal(600, info.Width);
        Assert.Equal(600, info.Height);
        Assert.Null(result.PhotoMetadata.CameraModel);
        Assert.Null(result.PhotoMetadata.DateTime);
        Assert.Equal(string.Empty, result.PhotoMetadata.DisplayText);
    }

    [Fact]
    public async Task CreateThumbnailAsync_FormatsExifMetadata()
    {
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.Model, "Canon EOS R5 \u00e9");
        exif.SetValue(ExifTag.DateTimeOriginal, "2024:05:06 07:08:09");
        exif.SetValue(ExifTag.FocalLength, new Rational(50, 1));
        exif.SetValue(ExifTag.FNumber, new Rational(28, 10));
        exif.SetValue(ExifTag.ISOSpeedRatings, new ushort[] { 400 });
        exif.SetValue(ExifTag.ExposureTime, new Rational(1, 250));
        await using var source = await CreateJpegAsync(400, 400, exif);

        var result = await service.CreateThumbnailAsync(source, CancellationToken.None);

        var metadata = result.PhotoMetadata;
        Assert.Equal("Canon EOS R5", metadata.CameraModel);
        Assert.Equal("2024-05-06 07:08:09", metadata.DateTime);
        Assert.Equal("50 mm", metadata.FocalLength);
        Assert.Equal("f/2.8", metadata.Aperture);
        Assert.Equal("ISO 400", metadata.Iso);
        Assert.Equal("1/250 s", metadata.ShutterSpeed);
    }

    [Fact]
    public async Task CreateThumbnailAsync_WithInvalidImage_Throws()
    {
        await using var source = new MemoryStream([1, 2, 3, 4]);

        await Assert.ThrowsAnyAsync<Exception>(
            () => service.CreateThumbnailAsync(source, CancellationToken.None));
    }

    private static async Task<MemoryStream> CreateJpegAsync(int width, int height, ExifProfile? exif)
    {
        using var image = new Image<Rgba32>(width, height, new Rgba32(10, 120, 200));
        if (exif is not null)
        {
            image.Metadata.ExifProfile = exif;
        }

        var stream = new MemoryStream();
        await image.SaveAsJpegAsync(stream, new JpegEncoder());
        stream.Position = 0;
        return stream;
    }
}
