using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using SkiaSharp;
using Spikylin.Features.Gallery.Dto;
using Spikylin.Features.Gallery.Services.Interfaces;
using System.Globalization;
using System.Text;

namespace Spikylin.Features.Gallery.Services;

public sealed class SkiaSharpService : IImageProcessingService
{
    private const int ThumbnailSize = 600;

    public async Task<ThumbnailResult> CreateThumbnailAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        await using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        using var data = SKData.CreateCopy(buffer.ToArray());
        using var codec = SKCodec.Create(data) ?? throw new InvalidDataException("The image format is invalid or unsupported.");
        using var decoded = new SKBitmap(codec.Info);
        var result = codec.GetPixels(decoded.Info, decoded.GetPixels());
        if (result != SKCodecResult.Success)
        {
            throw new InvalidDataException($"Unable to decode image: {result}.");
        }

        buffer.Position = 0;
        var metadata = ReadMetadata(buffer);
        cancellationToken.ThrowIfCancellationRequested();

        using var oriented = Orient(decoded, codec.EncodedOrigin);
        using var thumbnail = new SKBitmap(ThumbnailSize, ThumbnailSize);
        using (var canvas = new SKCanvas(thumbnail))
        {
            var size = Math.Min(oriented.Width, oriented.Height);
            var left = (oriented.Width - size) / 2f;
            var top = (oriented.Height - size) / 2f;
            var crop = new SKRect(left, top, left + size, top + size);
            var destination = new SKRect(0, 0, ThumbnailSize, ThumbnailSize);
            canvas.DrawBitmap(oriented, crop, destination, new SKSamplingOptions(SKCubicResampler.Mitchell));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var image = SKImage.FromBitmap(thumbnail);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, 82)
            ?? throw new InvalidDataException("Unable to encode thumbnail as WebP.");
        cancellationToken.ThrowIfCancellationRequested();
        return new ThumbnailResult(encoded.ToArray(), metadata, "image/webp");
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var width = source.Width;
        var height = source.Height;
        var swapDimensions = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var output = new SKBitmap(swapDimensions ? height : width, swapDimensions ? width : height);
        using var canvas = new SKCanvas(output);
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => Matrix(-1, 0, width, 0, 1, 0),
            SKEncodedOrigin.BottomRight => Matrix(-1, 0, width, 0, -1, height),
            SKEncodedOrigin.BottomLeft => Matrix(1, 0, 0, 0, -1, height),
            SKEncodedOrigin.LeftTop => Matrix(0, 1, 0, 1, 0, 0),
            SKEncodedOrigin.RightTop => Matrix(0, -1, height, 1, 0, 0),
            SKEncodedOrigin.RightBottom => Matrix(0, -1, height, -1, 0, width),
            SKEncodedOrigin.LeftBottom => Matrix(0, 1, 0, -1, 0, width),
            _ => SKMatrix.Identity
        };
        canvas.Concat(matrix);
        canvas.DrawBitmap(source, 0, 0, SKSamplingOptions.Default);
        return output;
    }

    private static SKMatrix Matrix(float scaleX, float skewX, float transX, float skewY, float scaleY, float transY) => new()
    {
        ScaleX = scaleX,
        SkewX = skewX,
        TransX = transX,
        SkewY = skewY,
        ScaleY = scaleY,
        TransY = transY,
        Persp2 = 1
    };

    private static PhotoMetadata ReadMetadata(Stream source)
    {
        var directories = ImageMetadataReader.ReadMetadata(source);
        var ifd0 = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
        var exif = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();
        var camera = ToAsciiOnly(ifd0?.GetString(ExifDirectoryBase.TagModel))?.Trim();
        var dateText = ToAsciiOnly(exif?.GetString(ExifDirectoryBase.TagDateTimeOriginal));
        var date = DateTime.TryParseExact(dateText, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var dateTime)
            ? dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : dateText;

        return new PhotoMetadata(
            camera,
            date,
            FormatRational(exif, ExifDirectoryBase.TagFocalLength, value => $"{value:0.#} mm"),
            FormatRational(exif, ExifDirectoryBase.TagFNumber, value => $"f/{value:0.#}"),
            exif?.TryGetInt32(ExifDirectoryBase.TagIsoEquivalent, out var iso) == true ? $"ISO {iso}" : null,
            FormatRational(exif, ExifDirectoryBase.TagExposureTime, value => value >= 1
                ? $"{value:0.##} s" : value > 0 ? $"1/{Math.Round(1 / value)} s" : null));
    }

    private static string? FormatRational(ExifSubIfdDirectory? directory, int tag, Func<double, string?> format)
    {
        if (directory?.TryGetRational(tag, out var value) != true || value.Denominator == 0)
        {
            return null;
        }

        return format(value.ToDouble());
    }

    private static string? ToAsciiOnly(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var result = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (character <= 127)
            {
                result.Append(character);
            }
        }

        return result.ToString();
    }
}
