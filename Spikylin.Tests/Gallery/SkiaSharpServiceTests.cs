using SkiaSharp;
using Spikylin.Features.Gallery.Services;

namespace Spikylin.Tests.Gallery;

public class SkiaSharpServiceTests
{
    private readonly SkiaSharpService service = new();

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task CreateThumbnailAsync_ProducesSquareWebpWithoutExif(SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(1200, 800);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.CornflowerBlue);
        }
        using var source = Encode(bitmap, format);

        var result = await service.CreateThumbnailAsync(source);

        Assert.Equal("image/webp", result.ContentType);
        using var encoded = SKData.CreateCopy(result.Content);
        using var codec = SKCodec.Create(encoded);
        Assert.NotNull(codec);
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        Assert.Equal(600, codec.Info.Width);
        Assert.Equal(600, codec.Info.Height);
        Assert.Null(result.PhotoMetadata.CameraModel);
        Assert.Null(result.PhotoMetadata.DateTime);
        Assert.Equal(string.Empty, result.PhotoMetadata.DisplayText);
    }

    [Fact]
    public async Task CreateThumbnailAsync_DecodesGif()
    {
        using var source = new MemoryStream(Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7"));

        var result = await service.CreateThumbnailAsync(source);

        using var thumbnail = SKBitmap.Decode(result.Content);
        Assert.NotNull(thumbnail);
        Assert.Equal(600, thumbnail.Width);
        Assert.Equal(600, thumbnail.Height);
    }

    [Fact]
    public async Task CreateThumbnailAsync_ReadsNonSeekableSource()
    {
        using var image = CreateJpegWithExif(1);
        using var source = new NonSeekableStream(image.ToArray());

        var result = await service.CreateThumbnailAsync(source);

        Assert.Equal("image/webp", result.ContentType);
        Assert.Equal("Canon EOS R5", result.PhotoMetadata.CameraModel);
        Assert.True(source.CanRead);
    }

    [Fact]
    public async Task CreateThumbnailAsync_FormatsExifMetadata()
    {
        using var source = CreateJpegWithExif(1);

        var result = await service.CreateThumbnailAsync(source);

        Assert.Equal("Canon EOS R5", result.PhotoMetadata.CameraModel);
        Assert.Equal("2024-05-06 07:08:09", result.PhotoMetadata.DateTime);
        Assert.Equal("50 mm", result.PhotoMetadata.FocalLength);
        Assert.Equal("f/2.8", result.PhotoMetadata.Aperture);
        Assert.Equal("ISO 400", result.PhotoMetadata.Iso);
        Assert.Equal("1/250 s", result.PhotoMetadata.ShutterSpeed);
    }

    [Theory]
    [InlineData(1, "red", "green", "blue", "yellow")]
    [InlineData(2, "green", "red", "yellow", "blue")]
    [InlineData(3, "yellow", "blue", "green", "red")]
    [InlineData(4, "blue", "yellow", "red", "green")]
    [InlineData(5, "red", "blue", "green", "yellow")]
    [InlineData(6, "blue", "red", "yellow", "green")]
    [InlineData(7, "yellow", "green", "blue", "red")]
    [InlineData(8, "green", "yellow", "red", "blue")]
    public async Task CreateThumbnailAsync_AppliesExifOrientation(ushort orientation, string topLeft, string topRight, string bottomLeft, string bottomRight)
    {
        using var source = CreateJpegWithExif(orientation);

        var result = await service.CreateThumbnailAsync(source);

        using var image = SKBitmap.Decode(result.Content);
        Assert.Equal(topLeft, ColorName(image.GetPixel(150, 150)));
        Assert.Equal(topRight, ColorName(image.GetPixel(450, 150)));
        Assert.Equal(bottomLeft, ColorName(image.GetPixel(150, 450)));
        Assert.Equal(bottomRight, ColorName(image.GetPixel(450, 450)));
    }

    [Fact]
    public async Task CreateThumbnailAsync_CenterCropsWideImages()
    {
        using var bitmap = new SKBitmap(300, 100);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Red);
            using var paint = new SKPaint { Color = SKColors.Blue };
            canvas.DrawRect(100, 0, 100, 100, paint);
        }
        using var source = Encode(bitmap, SKEncodedImageFormat.Png);

        var result = await service.CreateThumbnailAsync(source);

        using var thumbnail = SKBitmap.Decode(result.Content);
        Assert.Equal("blue", ColorName(thumbnail.GetPixel(50, 300)));
        Assert.Equal("blue", ColorName(thumbnail.GetPixel(550, 300)));
    }

    [Fact]
    public async Task CreateThumbnailAsync_WithInvalidImage_Throws()
    {
        using var source = new MemoryStream([1, 2, 3, 4]);
        await Assert.ThrowsAsync<InvalidDataException>(() => service.CreateThumbnailAsync(source));
    }

    [Fact]
    public async Task CreateThumbnailAsync_WhenCancelled_Throws()
    {
        using var source = CreateJpegWithExif(1);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CreateThumbnailAsync(source, cancellation.Token));
    }

    private static MemoryStream CreateJpegWithExif(ushort orientation)
    {
        using var bitmap = new SKBitmap(200, 200);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint())
        {
            paint.Color = SKColors.Red;
            canvas.DrawRect(0, 0, 100, 100, paint);
            paint.Color = SKColors.Green;
            canvas.DrawRect(100, 0, 100, 100, paint);
            paint.Color = SKColors.Blue;
            canvas.DrawRect(0, 100, 100, 100, paint);
            paint.Color = SKColors.Yellow;
            canvas.DrawRect(100, 100, 100, 100, paint);
        }
        using var jpeg = Encode(bitmap, SKEncodedImageFormat.Jpeg);
        var exif = CreateExif(orientation);
        var jpegBytes = jpeg.ToArray();
        var result = new MemoryStream();
        result.Write(jpegBytes, 0, 2);
        result.WriteByte(0xff);
        result.WriteByte(0xe1);
        var segmentLength = exif.Length + 2;
        result.WriteByte((byte)(segmentLength >> 8));
        result.WriteByte((byte)segmentLength);
        result.Write(exif);
        result.Write(jpegBytes, 2, jpegBytes.Length - 2);
        result.Position = 0;
        return result;
    }

    private static byte[] CreateExif(ushort orientation)
    {
        using var tiff = new MemoryStream();
        using var writer = new BinaryWriter(tiff);
        writer.Write((byte)'I'); writer.Write((byte)'I');
        writer.Write((ushort)42); writer.Write(8u);
        writer.Write((ushort)3);
        WriteEntry(writer, 0x0110, 2, 13, 116);
        WriteEntry(writer, 0x0112, 3, 1, orientation);
        WriteEntry(writer, 0x8769, 4, 1, 50);
        writer.Write(0u);
        writer.Write((ushort)5);
        WriteEntry(writer, 0x829a, 5, 1, 149);
        WriteEntry(writer, 0x829d, 5, 1, 157);
        WriteEntry(writer, 0x8827, 3, 1, 400);
        WriteEntry(writer, 0x9003, 2, 20, 129);
        WriteEntry(writer, 0x920a, 5, 1, 165);
        writer.Write(0u);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("Canon EOS R5\0"));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("2024:05:06 07:08:09\0"));
        writer.Write(1u); writer.Write(250u);
        writer.Write(28u); writer.Write(10u);
        writer.Write(50u); writer.Write(1u);
        return [.. "Exif\0\0"u8.ToArray(), .. tiff.ToArray()];
    }

    private static void WriteEntry(BinaryWriter writer, ushort tag, ushort type, uint count, uint value)
    {
        writer.Write(tag);
        writer.Write(type);
        writer.Write(count);
        writer.Write(value);
    }

    private static MemoryStream Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 100);
        return new MemoryStream(data.ToArray());
    }

    private static string ColorName(SKColor color)
    {
        if (color.Red > 180 && color.Green > 180) return "yellow";
        if (color.Red > color.Green && color.Red > color.Blue) return "red";
        return color.Green > color.Blue ? "green" : "blue";
    }

    private sealed class NonSeekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
    }
}
