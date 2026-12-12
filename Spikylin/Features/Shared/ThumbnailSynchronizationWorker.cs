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
            var existingManifest = await ReadManifestAsync(cancellationToken).ConfigureAwait(false);
            var thumbnailsByKey = thumbnails.ToDictionary(item => item.Key, StringComparer.Ordinal);
            var manifestByKey = existingManifest.GroupBy(item => item.Key, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Last(), StringComparer.Ordinal);
            var originalsByThumbnailKey = originals.Where(item => Helper.IsImage(item.Key))
                .ToDictionary(item => BuildThumbnailKey(item.Key), StringComparer.Ordinal);

            var manifest = new List<ManifestThumbnail>();
            foreach (var (thumbnailKey, original) in originalsByThumbnailKey)
            {
                if (string.IsNullOrEmpty(original.ETag))
                {
                    throw new InvalidDataException($"Original '{original.Key}' has no ETag.");
                }

                if (!thumbnailsByKey.TryGetValue(thumbnailKey, out var thumbnail)
                    || original.LastModified > thumbnail.LastModified
                    || !manifestByKey.TryGetValue(thumbnailKey, out var entry)
                    || entry.SourceETag != original.ETag
                    || entry.SourceLastModified != original.LastModified
                    || entry.PhotoMetadata?.OriginalPhotoUrl != Helper.BuildUri(options.WebsiteEndpoint, original.Key).AbsoluteUri)
                {
                    var photo = await UploadThumbnailAsync(original.Key, thumbnailKey, cancellationToken).ConfigureAwait(false);
                    entry = new ManifestThumbnail(photo.Key, photo.Url, photo.PhotoMetadata, original.ETag, original.LastModified);
                }

                manifest.Add(entry);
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

            foreach (var thumbnail in thumbnails.Where(item =>
                item.Key.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
                && !originalsByThumbnailKey.ContainsKey(item.Key)))
            {
                await s3Clients.SpikylinS3.DeleteObjectAsync(new DeleteObjectRequest
                {
                    BucketName = options.BucketName,
                    Key = thumbnail.Key,
                }, cancellationToken).ConfigureAwait(false);

                logger.LogInformation("Deleted orphaned thumbnail {ThumbnailKey}", thumbnail.Key);
            }
        }

        private async Task<List<ManifestThumbnail>> ReadManifestAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var response = await s3Clients.SpikylinS3.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = options.BucketName,
                    Key = ManifestKey
                }, cancellationToken).ConfigureAwait(false);

                return await JsonSerializer.DeserializeAsync<List<ManifestThumbnail>>(
                    response.ResponseStream, cancellationToken: cancellationToken).ConfigureAwait(false)
                    ?? throw new JsonException("The thumbnail manifest must contain an array.");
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
                    item.LastModified ?? throw new InvalidDataException($"Object '{item.Key}' has no last-modified timestamp."),
                    item.ETag)));
                continuationToken = response.IsTruncated == true
                    ? response.NextContinuationToken ?? throw new InvalidDataException("Truncated S3 listing has no continuation token.")
                    : null;
                if (response.IsTruncated == true && string.IsNullOrWhiteSpace(continuationToken))
                {
                    throw new InvalidDataException("Truncated S3 listing has an empty continuation token.");
                }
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

        private sealed record StoredObject(string Key, DateTimeOffset LastModified, string? ETag);
        private sealed record ManifestThumbnail(
            string Key, Uri Url, PhotoMetadata PhotoMetadata, string? SourceETag, DateTimeOffset? SourceLastModified)
            : PhotoThumbnail(Key, Url, PhotoMetadata);
    }
}
