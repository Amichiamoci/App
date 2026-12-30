using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Amichiamoci.Tests.Security;

/// <summary>
/// Which addresses need a login.
/// The app lists its own addresses, so a new page fails these tests until its author decides who can open it.
/// </summary>
public sealed partial class AccessControlTests : IDisposable
{
    private static readonly string[] Private =
    [
        "GET /account/password",
        "GET /eventi/{id:int:min(1)}/partecipa",
        "GET /iscrizioni",
        "GET /iscrizioni/iscrivi/{id:int}",
        "GET /iscrizioni/persona/{id:int?}",
        "POST /account/password",
        "POST /esci",
        "POST /eventi/{id:int:min(1)}/partecipa",
        "POST /iscrizioni/iscrivi/{id:int}",
        "POST /iscrizioni/persona/{id:int?}"
    ];

    /// <summary>The only forms for people who are not signed in yet.</summary>
    private static readonly string[] GuestForms =
    [
        "POST /accedi",
        "POST /accesso-esterno",
        "POST /conferma-email",
        "POST /crea-account",
        "POST /nuova-password",
        "POST /recupera-password"
    ];

    private readonly FakeStaffApi staffApi = new();
    private readonly AppInstance app;
    private readonly Browser browser;

    public AccessControlTests() => browser = new(app = new(staffApi));

    public void Dispose() => app.Dispose();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex RouteParameter();

    private string[] Addresses(Func<ActionDescriptor, bool> filter) =>
    [
        .. from action in app.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
           where filter(action)
           from method in action.EndpointMetadata.OfType<HttpMethodMetadata>().SelectMany(metadata => metadata.HttpMethods).Distinct()
           let address = $"{method} /{action.AttributeRouteInfo!.Template}"
           orderby address
           select address
    ];

    private static (HttpMethod Method, string Address) Example(string route) =>
        (new(route.Split(' ')[0]), RouteParameter().Replace(route.Split(' ')[1], "2"));

    private static bool NeedsLogin(ActionDescriptor action) => action.EndpointMetadata.OfType<IAuthorizeData>().Any();

    [Fact]
    public void PrivatePagesAndGuestFormsAreKnown()
    {
        Assert.Equal(Private, Addresses(NeedsLogin));
        Assert.Equal(GuestForms, Addresses(action => !NeedsLogin(action)).Where(address => !address.StartsWith("GET ")));
    }

    [Fact]
    public async Task GuestsReachNoPrivatePage()
    {
        foreach (var route in Private)
        {
            var (method, address) = Example(route);
            var response = await browser.Send(new(method, address));
            Assert.True(response.StatusCode == HttpStatusCode.Redirect, $"{route} answered {response.StatusCode}.");
            Assert.StartsWith(Browser.Site + "/accedi?ReturnUrl=", response.Headers.Location?.AbsoluteUri);
        }
        // This public page has a private filter.
        Assert.StartsWith("/accedi", (await browser.Open("/partite?mine=true")).Address);
        // The Staff API is not even asked.
        Assert.Empty(staffApi.Requests);
    }

    /// <summary>Another site could otherwise make the browser of a signed-in user send a form.</summary>
    [Fact]
    public async Task EveryFormRefusesOtherSites()
    {
        await browser.Login(staffApi.Ada);
        staffApi.Clear();
        foreach (var route in Private.Concat(GuestForms).Where(route => route.StartsWith("POST ")))
        {
            var response = await browser.PostWithoutToken(Example(route).Address);
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{route} answered {response.StatusCode}.");
        }
        Assert.Empty(staffApi.Requests);
        Assert.NotNull(browser.Session);
    }

    [Fact]
    public async Task AFormOpenedByOneUserCannotBeSentByAnother()
    {
        await browser.Login(staffApi.Ada);
        var form = await browser.Open("/iscrizioni/persona");
        await (await browser.Open("/account")).Submit("Esci");
        await browser.Login(staffApi.Bruno);
        Assert.Equal(HttpStatusCode.BadRequest, (await form.Submit("Salva anagrafica")).Status);
        Assert.Empty(staffApi.Changes);
    }
}
