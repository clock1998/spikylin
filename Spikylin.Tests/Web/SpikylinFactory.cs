using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Spikylin.Features.Gallery.Dto;
using Spikylin.Features.Gallery.Services.Interfaces;
using Spikylin.Features.Shared;

namespace Spikylin.Tests.Web;

public sealed class SpikylinFactory : WebApplicationFactory<Program>
{
    public IReadOnlyList<PhotoThumbnail> Thumbnails { get; set; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            // The worker talks to S3; keep the tests hermetic.
            var worker = services.Single(d => d.ImplementationType == typeof(S3ThumbnailSynchronizationWorker));
            services.Remove(worker);

            services.AddSingleton<IThumbnailService>(new FakeThumbnailService(() => Thumbnails));
        });
    }

    private sealed class FakeThumbnailService(Func<IReadOnlyList<PhotoThumbnail>> source) : IThumbnailService
    {
        public Task<IReadOnlyList<PhotoThumbnail>> GetThumbnailsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(source());
    }
}
