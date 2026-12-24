using Amazon.Runtime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Spikylin.Features.Gallery.Dto;
using Spikylin.Features.Gallery.Services.Interfaces;
using Spikylin.Pages.Gallery.Partials;

namespace Spikylin.Pages.Gallery;

public class IndexModel(
    IThumbnailService thumbnailService,
    ILogger<IndexModel> logger) : PageModel
{
    public IReadOnlyList<PhotoThumbnail> Thumbnails { get; private set; } = [];

    public record Photo(string OriginalPhotoUrl, string Metadata);
    public string? LoadError { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            var photos = await thumbnailService.GetThumbnailsAsync(cancellationToken);
            Thumbnails = photos.ToArray();
        }
        catch (AmazonServiceException exception)
        {
            logger.LogError(exception, "Unable to load photography from the S3 endpoint.");
            LoadError = "Photography is temporarily unavailable.";
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Unable to load photography from the S3 endpoint.");
            LoadError = "Photography is temporarily unavailable.";
        }
    }

    public async Task<IActionResult> OnGetFullSizePhotoAsync(
        Photo photo,
        CancellationToken cancellationToken)
    {
        if (photo is null)
        {
            return BadRequest();
        }

        //var metadata = await galleryService.GetPhotoMetadataAsync(photo.Key, cancellationToken);
        return Partial("Partials/_ModalImagePartial", new _ModalImagePartialModel
        {
            OriginalPhotoUrl = photo.OriginalPhotoUrl,
            Metadata = photo.Metadata
        });
    }
}