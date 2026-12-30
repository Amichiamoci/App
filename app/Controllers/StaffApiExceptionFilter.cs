using System.Net;
using Amichiamoci.App.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Amichiamoci.App.Controllers;

/// <summary>Handles the Staff API failures that a controller leaves to the page as a whole.</summary>
public sealed class StaffApiExceptionFilter : IAsyncExceptionFilter
{
    public async Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.Exception is not ApiException error)
        {
            return;
        }

        var http = context.HttpContext;
        if (error.Status == HttpStatusCode.Forbidden && http.User.Identity?.IsAuthenticated == true)
        {
            // The Staff API refuses reads only for an expired or revoked session, which a new login replaces.
            await http.SignOutAsync();
            var returnUrl = http.Request.Path + http.Request.QueryString;
            context.Result = new RedirectToActionResult(
                nameof(AccountController.Login), "Account", new { returnUrl });
            return;
        }

        if (error.Status == HttpStatusCode.BadRequest)
        {
            // The address contains an ID or filter that the Staff API does not accept.
            context.Result = new BadRequestResult();
            return;
        }

        context.Result = new ViewResult
        {
            ViewName = "Unavailable",
            StatusCode = StatusCodes.Status503ServiceUnavailable
        };
    }
}
