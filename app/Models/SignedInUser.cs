using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Amichiamoci.App.Models;

/// <summary>
/// Everything the app remembers about a user, stored only in their encrypted sign-in cookie.
/// Any other information is read from the Staff API when a page needs it.
/// </summary>
public sealed record SignedInUser(string Email, string Session)
{
    private const string SessionClaim = "staff_api_session";

    public static SignedInUser? From(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier) is { } email
        && principal.FindFirstValue(SessionClaim) is { } session
            ? new(email, session)
            : null;

    public ClaimsPrincipal ToPrincipal() => new(new ClaimsIdentity(
        [new(ClaimTypes.NameIdentifier, Email), new(SessionClaim, Session)],
        CookieAuthenticationDefaults.AuthenticationScheme));
}
