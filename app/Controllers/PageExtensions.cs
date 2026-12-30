using Amichiamoci.App.Models;
using Microsoft.AspNetCore.Mvc;

namespace Amichiamoci.App.Controllers;

/// <summary>
/// Shared helpers for the controllers.
/// They are not in a base class because the sitemap library finds only the controllers that derive directly from <see cref="Controller"/>.
/// </summary>
public static class PageExtensions
{
    /// <summary>TempData entry shown once at the top of the next page.</summary>
    public const string Notice = "Notice";

    extension(Controller controller)
    {
        /// <summary>The user restored from the cookie of this request, or null for a guest.</summary>
        public SignedInUser? CurrentUser => SignedInUser.From(controller.User);

        public RedirectToActionResult RedirectWithNotice(string message, string action, string? controllerName = null)
        {
            controller.TempData[Notice] = message;
            return controller.RedirectToAction(action, controllerName);
        }
    }
}
