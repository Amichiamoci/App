using System.Net;

namespace Amichiamoci.App.Models;

/// <summary>A Staff API request that failed. The status is missing when no usable reply arrived.</summary>
public sealed class ApiException(HttpStatusCode? status = null) : Exception("Staff API request failed.")
{
    public HttpStatusCode? Status { get; } = status;

    /// <summary>The Staff API understood the user's request and refused it without changing anything.</summary>
    public bool Rejected => Status is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden;

    /// <summary>The same request could succeed shortly.</summary>
    public bool Temporary => Status is null or HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError;
}
