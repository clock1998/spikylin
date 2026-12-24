using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Spikylin.Features.Blog;
using System.Globalization;
using PostModel = Spikylin.Features.Blog.Dto.BlogPost;

namespace Spikylin.Pages.Blog;

public class IndexModel(IBlogRepository blogRepository) : PageModel
{
    public List<PostModel> Posts { get; private set; } = [];
    public List<string> Tags => Posts.SelectMany(post => post.Markdown.Meta.Tags).Distinct().ToList();

    public void OnGet()
    {
        LoadPosts();
    }

    public IActionResult OnGetFilterPosts(string tag)
    {
        LoadPosts();
        var filteredPosts = Posts.Where(post => post.Markdown.Meta.Tags.Contains(tag)).ToList();
        return Partial("Partials/_PostsPartial", filteredPosts);
    }

    private void LoadPosts()
    {
        Posts = blogRepository.GetPosts(CultureInfo.CurrentUICulture).ToList();
    }
}
