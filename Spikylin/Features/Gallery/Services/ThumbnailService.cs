using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Spikylin.Features.Gallery.Dto;
using Spikylin.Features.Gallery.Services.Interfaces;
using Spikylin.Features.Shared;
using System.Text.Json;

namespace Spikylin.Features.Gallery.Services;

public sealed class ThumbnailService(
    IAmazonS3 s3Client,
    IOptions<S3Options> options) : IThumbnailService
{
    public async Task<IReadOnlyList<PhotoThumbnail>> GetThumbnailsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await s3Client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = options.Value.BucketName,
                Key = "manifest.json"
            }, cancellationToken).ConfigureAwait(false);

            var thumbnails = await JsonSerializer.DeserializeAsync<List<PhotoThumbnail>>(
                response.ResponseStream, cancellationToken: cancellationToken).ConfigureAwait(false) ?? [];
            return thumbnails
                .OrderByDescending(thumbnail => thumbnail.PhotoMetadata.DateTime)
                .DistinctBy(thumbnail => thumbnail.Key, StringComparer.Ordinal)
                .ToArray();
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return Array.Empty<PhotoThumbnail>();
        }
    }
}