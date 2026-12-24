using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Spikylin.Features.Blog;
using Spikylin.Features.Blog.Dto;

namespace Spikylin.Pages.Post;

public class PostModel(IBlogRepository blogRepository) : PageModel
{
    public BlogPost Post { get; private set; } = null!;

    public IActionResult OnGet(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return NotFound();
        }

        var post = blogRepository.FindPublishedPost(fileName);
        if (post is null)
        {
            return NotFound();
        }

        Post = post;
        return Page();
    }
}
