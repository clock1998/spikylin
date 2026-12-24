using Spikylin.Features.Gallery.Dto;

namespace Spikylin.Features.Gallery.Services.Interfaces;

public interface IImageProcessingService
{
    Task<ThumbnailResult> CreateThumbnailAsync(
        Stream source,
        CancellationToken cancellationToken = default);
}
