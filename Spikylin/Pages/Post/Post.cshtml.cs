using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Spikylin.Features.Blog;
using Spikylin.Features.Blog.Dto;
using System.Text.RegularExpressions;

namespace Spikylin.Pages.Post;

public partial class PostModel(IWebHostEnvironment env, IMarkdownService markdownParser) : PageModel
{
    // Letters, digits, '_' and '-' separated by single dots (e.g. "my-post" or "my-post.fr").
    [GeneratedRegex(@"^[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)*$")]
    private static partial Regex SafeFileNameRegex();

    public BlogPost Post { get; private set; } = null!;

    public IActionResult OnGet(string fileName)
    {
        if (!SafeFileNameRegex().IsMatch(fileName))
        {
            return NotFound();
        }

        var contentPath = Path.Combine(env.ContentRootPath, "BlogPosts");
        var filePath = Path.Combine(contentPath, fileName + ".md");
        if (!System.IO.File.Exists(filePath))
        {
            return NotFound();
        }

        var markdownContent = System.IO.File.ReadAllText(filePath);
        Post = new BlogPost
        {
            FileName = fileName,
            Markdown = markdownParser.Parse(markdownContent, filePath)
        };
        return Page();
    }
}