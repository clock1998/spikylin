using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Spikylin.Pages
{
    public class CultureModel : PageModel
    {
        public IActionResult OnGetSet(string culture, string returnUrl)
        {
            if (!string.IsNullOrEmpty(culture))
            {
                Response.Cookies.Append(
                    CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                    new CookieOptions
                    {
                        Path = "/", // Make the cookie available for the whole application
                        Expires = DateTimeOffset.UtcNow.AddYears(1), // Cookie persistence
                        IsEssential = true, // Mark as essential if you use GDPR cookie consent
                        SameSite = SameSiteMode.Lax // Good security practice
                    }
                );
            }

            var destination = Url.IsLocalUrl(returnUrl) ? returnUrl : "/";
            if (string.Equals(Request.Headers["HX-Request"], "true", StringComparison.OrdinalIgnoreCase))
            {
                Response.Headers["HX-Redirect"] = destination;
                return new EmptyResult();
            }

            return LocalRedirect(destination);
        }
    }
}
