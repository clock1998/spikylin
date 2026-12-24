using Spikylin.Features.Blog.Dto;
using System.Globalization;

namespace Spikylin.Features.Blog;

public interface IBlogRepository
{
    IReadOnlyList<BlogPost> GetPosts(CultureInfo culture);
    BlogPost? FindPublishedPost(string fileName);
    MarkdownContent GetHomePage(CultureInfo culture);
}
