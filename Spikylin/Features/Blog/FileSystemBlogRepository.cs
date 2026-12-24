using Spikylin.Features.Blog.Dto;
using System.Globalization;

namespace Spikylin.Features.Blog;

public sealed class FileSystemBlogRepository : IBlogRepository
{
    private readonly IReadOnlyDictionary<string, BlogPost> posts;
    private readonly IReadOnlyDictionary<string, MarkdownContent> homePages;

    public FileSystemBlogRepository(IWebHostEnvironment environment, IMarkdownService markdownService)
    {
        var blogPath = Path.Combine(environment.ContentRootPath, "BlogPosts");
        posts = Directory.EnumerateFiles(blogPath, "*.md", SearchOption.AllDirectories)
            .Select(filePath => new BlogPost
            {
                FileName = Path.GetFileNameWithoutExtension(filePath),
                Markdown = markdownService.Parse(File.ReadAllText(filePath), filePath)
            })
            .ToDictionary(post => post.FileName, StringComparer.OrdinalIgnoreCase);

        var pagesPath = Path.Combine(environment.ContentRootPath, "Pages");
        homePages = new Dictionary<string, MarkdownContent>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = ReadHomePage(Path.Combine(pagesPath, "content.md"), markdownService),
            ["fr"] = ReadHomePage(Path.Combine(pagesPath, "content.fr.md"), markdownService)
        };
    }

    public IReadOnlyList<BlogPost> GetPosts(CultureInfo culture)
    {
        var isFrench = culture.TwoLetterISOLanguageName.Equals("fr", StringComparison.OrdinalIgnoreCase);
        return posts.Values
            .Where(post => post.Markdown.Meta.Published
                && post.FileName.EndsWith(".fr", StringComparison.OrdinalIgnoreCase) == isFrench)
            .OrderByDescending(post => post.Markdown.Meta.Date)
            .ToArray();
    }

    public BlogPost? FindPublishedPost(string fileName)
    {
        return posts.TryGetValue(fileName, out var post) && post.Markdown.Meta.Published
            ? post
            : null;
    }

    public MarkdownContent GetHomePage(CultureInfo culture)
    {
        var language = culture.TwoLetterISOLanguageName;
        return homePages.TryGetValue(language, out var page) ? page : homePages["en"];
    }

    private static MarkdownContent ReadHomePage(string filePath, IMarkdownService markdownService)
    {
        return markdownService.Parse(File.ReadAllText(filePath), filePath);
    }
}
