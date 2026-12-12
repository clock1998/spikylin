using Amazon.S3;
using Amazon.S3.Model;
using Spikylin.Features.Gallery.Dto;
using Spikylin.Features.Gallery.Services.Interfaces;
using System.Net;
using System.Text.Json;

namespace Spikylin.Features.Shared
{
    public sealed class S3ThumbnailSynchronizationWorker(
        S3Clients s3Clients,
        IImageSharpService imageSharpService,
        IConfiguration configuration,
        ILogger<S3ThumbnailSynchronizationWorker> logger) : BackgroundService
    {
        private const string OriginalPrefix = "gallery/";
        private const string ThumbnailPrefix = "gallery-thumbnail/";
        private const string ManifestKey = "manifest.json";
        private readonly S3Options options = configuration.GetSection("S3").Get<S3Options>() ?? new();
        private readonly TimeSpan interval = TimeSpan.FromMinutes(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(interval);
            logger.LogInformation("S3 thumbnail synchronization worker started. Interval: {Interval}", interval);

            do
            {
                try
                {
                    await SynchronizeAsync(stoppingToken).ConfigureAwait(false);
                    logger.LogInformation("S3 thumbnail synchronization completed.");
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "S3 thumbnail synchronization failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }

        private async Task SynchronizeAsync(CancellationToken cancellationToken)
        {
            var originals = await ListObjectsAsync(s3Clients.SpikylinS3, options.BucketName, OriginalPrefix, cancellationToken).ConfigureAwait(false);
            var thumbnails = await ListObjectsAsync(s3Clients.SpikylinS3, options.BucketName, ThumbnailPrefix, cancellationToken).ConfigureAwait(false);
            var thumbnailsByKey = thumbnails.ToDictionary(item => item.Key, StringComparer.Ordinal);
            var manifestByKey = (await ReadManifestAsync(cancellationToken).ConfigureAwait(false))
                .GroupBy(item => item.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
            var originalsByThumbnailKey = originals.Where(item => Helper.IsImage(item.Key))
                .ToDictionary(item => BuildThumbnailKey(item.Key), StringComparer.Ordinal);

            // Regenerate any thumbnail that is missing, older than its original, or not in the manifest.
            var manifest = new List<PhotoThumbnail>();
            foreach (var (thumbnailKey, original) in originalsByThumbnailKey)
            {
                if (thumbnailsByKey.TryGetValue(thumbnailKey, out var thumbnail)
                    && thumbnail.LastModified >= original.LastModified
                    && manifestByKey.TryGetValue(thumbnailKey, out var entry))
                {
                    manifest.Add(entry);
                }
                else
                {
                    manifest.Add(await UploadThumbnailAsync(original.Key, thumbnailKey, cancellationToken).ConfigureAwait(false));
                }
            }

            await using var stream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(manifest));
            await s3Clients.SpikylinS3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = options.BucketName,
                Key = ManifestKey,
                InputStream = stream,
                ContentType = "application/json",
                UseChunkEncoding = false
            }, cancellationToken).ConfigureAwait(false);

            foreach (var thumbnail in thumbnails.Where(item => !originalsByThumbnailKey.ContainsKey(item.Key)))
            {
                await s3Clients.SpikylinS3.DeleteObjectAsync(new DeleteObjectRequest
                {
                    BucketName = options.BucketName,
                    Key = thumbnail.Key,
                }, cancellationToken).ConfigureAwait(false);

                logger.LogInformation("Deleted orphaned thumbnail {ThumbnailKey}", thumbnail.Key);
            }
        }

        private async Task<List<PhotoThumbnail>> ReadManifestAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var response = await s3Clients.SpikylinS3.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = options.BucketName,
                    Key = ManifestKey
                }, cancellationToken).ConfigureAwait(false);

                return await JsonSerializer.DeserializeAsync<List<PhotoThumbnail>>(
                    response.ResponseStream, cancellationToken: cancellationToken).ConfigureAwait(false) ?? [];
            }
            catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
            {
                return [];
            }
        }

        private async Task<PhotoThumbnail> UploadThumbnailAsync(string originalPhotoKey, string thumbnailKey, CancellationToken cancellationToken)
        {
            using var sourceResponse = await s3Clients.SpikylinS3.GetObjectAsync(new GetObjectRequest
            {
                BucketName = options.BucketName,
                Key = originalPhotoKey,
            }, cancellationToken).ConfigureAwait(false);
            var thumbnail = await imageSharpService.CreateThumbnailAsync(sourceResponse.ResponseStream, cancellationToken).ConfigureAwait(false);
            
            await using var stream = new MemoryStream(thumbnail.Content, writable: false);
            try
            {
                var request = new PutObjectRequest
                {
                    BucketName = options.BucketName,
                    Key = thumbnailKey,
                    InputStream = stream,
                    ContentType = thumbnail.ContentType,
                    UseChunkEncoding = false,
                };
                var metadata = new PhotoMetadata(
                    thumbnail.PhotoMetadata.CameraModel ?? string.Empty,
                    thumbnail.PhotoMetadata.DateTime ?? string.Empty,
                    thumbnail.PhotoMetadata.FocalLength ?? string.Empty,
                    thumbnail.PhotoMetadata.Aperture ?? string.Empty,
                    thumbnail.PhotoMetadata.Iso ?? string.Empty,
                    thumbnail.PhotoMetadata.ShutterSpeed ?? string.Empty,
                    Helper.BuildUri(options.WebsiteEndpoint, originalPhotoKey).AbsoluteUri
                );                
                var uploadResponse = await s3Clients.SpikylinS3.PutObjectAsync(request, cancellationToken).ConfigureAwait(false);
                return new PhotoThumbnail (thumbnailKey, Helper.BuildUri(options.WebsiteEndpoint, thumbnailKey), metadata);
            }
            catch (AmazonS3Exception exception)
            {
                logger.LogError(
                    exception,
                    "Thumbnail upload failed. StatusCode: {StatusCode}, ErrorCode: {ErrorCode}, RequestId: {RequestId}, HostId: {HostId}",
                    exception.StatusCode,
                    exception.ErrorCode,
                    exception.RequestId,
                    exception.ResponseBody);

                throw;
            }

        }

        private async Task<IReadOnlyList<StoredObject>> ListObjectsAsync(
            IAmazonS3 client,
            string bucketName,
            string prefix,
            CancellationToken cancellationToken)
        {
            var objects = new List<StoredObject>();
            string? continuationToken = null;

            do
            {
                var response = await client.ListObjectsV2Async(new ListObjectsV2Request
                {
                    BucketName = bucketName,
                    ContinuationToken = continuationToken,
                    MaxKeys = 1_000,
                    Prefix = prefix,
                }, cancellationToken).ConfigureAwait(false);

                objects.AddRange((response.S3Objects ?? []).Select(item => new StoredObject(
                    item.Key,
                    item.LastModified ?? DateTime.UtcNow)));
                continuationToken = response.IsTruncated == true ? response.NextContinuationToken : null;
            }
            while (continuationToken is not null);

            return objects;
        }

        private static string BuildThumbnailKey(string sourceKey)
        {
            var relativeKey = sourceKey[OriginalPrefix.Length..];
            var extension = Path.GetExtension(relativeKey);
            return $"{ThumbnailPrefix}{relativeKey[..^extension.Length]}.webp";
        }

        private sealed record StoredObject(string Key, DateTimeOffset LastModified);
    }
}
