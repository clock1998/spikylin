using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Spikylin.Features.Shared;

public sealed class S3HealthCheck(IAmazonS3 s3Client, IOptions<S3Options> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await s3Client.ListObjectsV2Async(new ListObjectsV2Request
            {
                BucketName = options.Value.BucketName,
                Prefix = "manifest.json",
                MaxKeys = 1
            }, cancellationToken).ConfigureAwait(false);

            return HealthCheckResult.Healthy("S3 bucket is reachable.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Amazon.Runtime.AmazonServiceException exception)
        {
            return HealthCheckResult.Unhealthy("S3 bucket is not reachable.", exception);
        }
        catch (HttpRequestException exception)
        {
            return HealthCheckResult.Unhealthy("S3 endpoint is not reachable.", exception);
        }
    }
}
