using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Spikylin.Features.Gallery.Dto;
using Spikylin.Features.Gallery.Services.Interfaces;
using Spikylin.Features.Shared;
using System.Net;
using System.Text.Json;

namespace Spikylin.Tests.Shared;

public class ThumbnailSynchronizationWorkerTests
{
    [Fact]
    public async Task Synchronization_UploadsThumbnailsUnderThumbnailPrefix()
    {
        using var s3 = new FakeS3Client();
        using var worker = new S3ThumbnailSynchronizationWorker(
            s3,
            new FakeImageProcessingService(),
            Options.Create(new S3Options { BucketName = "test-bucket", WebsiteEndpoint = "https://static.example" }),
            NullLogger<S3ThumbnailSynchronizationWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await s3.ManifestWritten.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        Assert.Equal(new[] { "gallery-thumbnail/a.webp", "gallery-thumbnail/events/b.webp", "manifest.json" },
            s3.Uploads.Select(upload => upload.Key));
        Assert.All(s3.Uploads.Take(2), upload => Assert.Equal("image/webp", upload.ContentType));
        Assert.All(s3.Uploads, upload => Assert.Equal("test-bucket", upload.Bucket));
        var manifest = JsonSerializer.Deserialize<List<PhotoThumbnail>>(s3.Uploads.Last().Content);
        Assert.NotNull(manifest);
        Assert.Equal(new[] { "gallery-thumbnail/a.webp", "gallery-thumbnail/events/b.webp" },
            manifest.Select(item => item.Key));
        Assert.Equal("https://static.example/gallery-thumbnail/events/b.webp", manifest[1].Url.AbsoluteUri);
    }

    private sealed class FakeImageProcessingService : IImageProcessingService
    {
        public Task<ThumbnailResult> CreateThumbnailAsync(Stream source, CancellationToken cancellationToken = default)
            => Task.FromResult(new ThumbnailResult([1, 2, 3], new PhotoMetadata(null, null, null, null, null, null), "image/webp"));
    }

    private sealed class FakeS3Client() : AmazonS3Client(new BasicAWSCredentials("test", "test"), RegionEndpoint.USEast1)
    {
        public TaskCompletionSource ManifestWritten { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<(string Bucket, string Key, string ContentType, byte[] Content)> Uploads { get; } = [];

        public override Task<ListObjectsV2Response> ListObjectsV2Async(ListObjectsV2Request request, CancellationToken cancellationToken = default)
        {
            var objects = request.Prefix switch
            {
                "gallery/" => new List<S3Object>
                {
                    new() { Key = "gallery/a.jpg", LastModified = DateTime.UtcNow },
                    new() { Key = "gallery/events/b.png", LastModified = DateTime.UtcNow }
                },
                "gallery-thumbnail/" => [],
                _ => throw new InvalidOperationException($"Unexpected prefix: {request.Prefix}")
            };
            return Task.FromResult(new ListObjectsV2Response { S3Objects = objects, IsTruncated = false });
        }

        public override Task<GetObjectResponse> GetObjectAsync(GetObjectRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Key == "manifest.json")
            {
                throw new AmazonS3Exception("Not found") { StatusCode = HttpStatusCode.NotFound };
            }

            return Task.FromResult(new GetObjectResponse { ResponseStream = new MemoryStream([1]) });
        }

        public override async Task<PutObjectResponse> PutObjectAsync(PutObjectRequest request, CancellationToken cancellationToken = default)
        {
            using var content = new MemoryStream();
            await request.InputStream.CopyToAsync(content, cancellationToken);
            Uploads.Add((request.BucketName, request.Key, request.ContentType, content.ToArray()));
            if (request.Key == "manifest.json")
            {
                ManifestWritten.TrySetResult();
            }

            return new PutObjectResponse();
        }
    }
}
