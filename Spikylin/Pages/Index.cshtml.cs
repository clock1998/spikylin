using Microsoft.AspNetCore.Mvc.RazorPages;
using Spikylin.Features.Blog;
using System.Globalization;

namespace Spikylin.Pages;

public class IndexModel(IBlogRepository blogRepository) : PageModel
{
    public string Html { get; private set; } = string.Empty;

    public void OnGet()
    {
        Html = blogRepository.GetHomePage(CultureInfo.CurrentUICulture).Html;
    }
}
