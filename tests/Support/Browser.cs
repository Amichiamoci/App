using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace Amichiamoci.Tests.Support;

/// <summary>
/// A person with a browser: it keeps the cookies, follows the redirects and fills in the forms that the app shows.
/// Its cookies follow it to whichever instance of the app answers.
/// </summary>
public sealed class Browser(AppInstance app)
{
    public const string Site = "https://app.invalid";

    private const string SignInCookie = "__Oltre-tutto-tutt-altro";

    private readonly CookieContainer cookies = new();

    /// <summary>The instance that receives the next request.</summary>
    public AppInstance App { get; set; } = app;

    /// <summary>The value of the sign-in cookie, or null for a guest.</summary>
    public string? Session
    {
        get => cookies.GetAllCookies().FirstOrDefault(cookie => cookie.Name == SignInCookie)?.Value;
        set => cookies.Add(new Cookie(SignInCookie, value, "/", "app.invalid"));
    }

    public async Task<Page> Open(string address) => await Follow(await Get(address), address);

    /// <summary>Signs in through the form, and lands on the page that asked for it.</summary>
    public async Task<Page> Login(FakeUser user, string returnUrl = "/") =>
        await (await Open("/accedi?returnUrl=" + Uri.EscapeDataString(returnUrl)))
            .Submit("Accedi", ("Indirizzo email", user.Email), ("Password", user.Password));

    /// <summary>Sends one request without following its redirect.</summary>
    public Task<HttpResponseMessage> Get(string address) => Send(new(HttpMethod.Get, address));

    /// <summary>
    /// Sends a form written by hand, as an attacker would.
    /// The antiforgery token is valid, so that the test reaches the checks after it.
    /// </summary>
    public async Task<HttpResponseMessage> Post(string address, params (string Name, string Value)[] fields)
    {
        // Both pages have a form for every visitor who can open them.
        var page = await Open(Session is null ? "/accedi" : "/account");
        return await PostWithoutToken(address, [.. fields, (Page.TokenField, page.Token)]);
    }

    public Task<HttpResponseMessage> PostWithoutToken(string address, params (string Name, string Value)[] fields) =>
        Send(new(HttpMethod.Post, address)
        {
            Content = new FormUrlEncodedContent(fields.Select(field => KeyValuePair.Create(field.Name, field.Value)))
        });

    public async Task<HttpResponseMessage> Send(HttpRequestMessage request)
    {
        var url = new Uri(new Uri(Site), request.RequestUri!);
        using var client = App.CreateClient(new() { BaseAddress = new(Site), AllowAutoRedirect = false, HandleCookies = false });
        if (cookies.GetCookieHeader(url) is { Length: > 0 } header)
        {
            request.Headers.Add("Cookie", header);
        }
        var response = await client.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            foreach (var value in values)
            {
                cookies.SetCookies(url, value);
            }
        }
        return response;
    }

    /// <summary>Follows the redirects inside the app and stops at those to other sites.</summary>
    public async Task<Page> Follow(HttpResponseMessage response, string address)
    {
        for (var redirects = 0; response.Headers.Location is { } location; redirects++)
        {
            Assert.InRange(redirects, 0, 5);
            var target = new Uri(new Uri(Site), location);
            if (target.GetLeftPart(UriPartial.Authority) != Site)
            {
                address = target.AbsoluteUri;
                break;
            }
            address = target.PathAndQuery;
            response = await Get(address);
        }
        var html = await response.Content.ReadAsStringAsync();
        return new(this, address, response, html, await new HtmlParser().ParseDocumentAsync(html));
    }
}

/// <summary>A file chosen in a form.</summary>
public sealed record Attachment(string Name, string Contents);

/// <summary>What the browser shows after a request.</summary>
public sealed class Page(Browser browser, string address, HttpResponseMessage response, string html, IHtmlDocument document)
{
    public const string TokenField = "__RequestVerificationToken";

    public string Address { get; } = address;
    public HttpStatusCode Status { get; } = response.StatusCode;
    public HttpResponseMessage Response { get; } = response;
    public string Html { get; } = html;
    public IHtmlDocument Document { get; } = document;

    public string Heading => Clean(Document.QuerySelector("main h1")?.TextContent);

    /// <summary>The visible words of the page, without its menu and footer.</summary>
    public string Text => Clean(Document.QuerySelector("main")?.TextContent);

    /// <summary>The confirmation shown after a completed operation.</summary>
    public string Notice => Clean(Document.QuerySelector("[role=status]")?.TextContent);

    public string[] Errors => Texts(".field-validation-error, .validation-summary-errors li");

    public string Token => Document.QuerySelector($"input[name={TokenField}]")?.GetAttribute("value")
        ?? throw new InvalidOperationException($"No form in {Address}.");

    public string[] Texts(string selector) => [.. Document.QuerySelectorAll(selector).Select(element => Clean(element.TextContent))];

    /// <summary>Opens the link whose name is, or starts with, this one.</summary>
    public Task<Page> Follow(string name)
    {
        var links = Document.QuerySelectorAll<IHtmlAnchorElement>("main a[href]")
            .ToLookup(link => link.GetAttribute("aria-label") ?? Clean(link.TextContent));
        var link = links[name].FirstOrDefault()
            ?? links.FirstOrDefault(group => group.Key.StartsWith(name + " "))?.First();
        Assert.True(link is not null, $"No link «{name}» in {Address}: {Text}");
        return browser.Open(link.GetAttribute("href")!);
    }

    /// <summary>The field with this label.</summary>
    public IHtmlElement Field(string label)
    {
        var target = Document.QuerySelectorAll<IHtmlLabelElement>("main label").FirstOrDefault(item => Clean(item.TextContent) == label);
        Assert.True(target is not null, $"No field «{label}» in {Address}: {Text}");
        return Assert.IsAssignableFrom<IHtmlElement>(Document.GetElementById(target.HtmlFor!));
    }

    /// <summary>
    /// Fills in the fields with these labels and presses the button, sending every other field as the page contains it.
    /// Values can be text, the text of an option, true for a checkbox or files.
    /// </summary>
    public async Task<Page> Submit(string button, params (string Label, object Value)[] values)
    {
        var form = Document.QuerySelectorAll<IHtmlButtonElement>("main form button")
            .FirstOrDefault(item => Clean(item.TextContent) == button)?.Form;
        Assert.True(form is not null, $"No button «{button}» in {Address}: {Text}");

        var files = new List<(string Name, Attachment File)>();
        foreach (var (label, value) in values)
        {
            switch (Field(label), value)
            {
                case (IHtmlInputElement input, Attachment[] attachments):
                    files.AddRange(attachments.Select(file => (input.Name!, file)));
                    break;
                case (IHtmlInputElement { Type: "checkbox" } input, bool check):
                    input.IsChecked = check;
                    break;
                case (IHtmlInputElement input, string text):
                    input.Value = text;
                    break;
                case (IHtmlTextAreaElement area, string text):
                    area.Value = text;
                    break;
                case (IHtmlSelectElement select, string text):
                    var option = select.Options.FirstOrDefault(option => Clean(option.TextContent) == text);
                    Assert.True(option is not null, $"No option «{text}» for «{label}».");
                    select.Value = option.Value;
                    break;
                default:
                    throw new ArgumentException($"«{label}» does not accept this value.");
            }
        }

        var action = form.GetAttribute("action") is { Length: > 0 } target ? target : Address;
        var fields = Fields(form).ToArray();
        if (form.Method == "get")
        {
            return await browser.Open($"{action}?{await new FormUrlEncodedContent(fields).ReadAsStringAsync()}");
        }
        HttpContent content = form.Enctype == "multipart/form-data" ? Multipart(fields, files) : new FormUrlEncodedContent(fields);
        return await browser.Follow(await browser.Send(new(HttpMethod.Post, action) { Content = content }), action);
    }

    /// <summary>The fields that a browser would send.</summary>
    private static IEnumerable<KeyValuePair<string, string>> Fields(IHtmlFormElement form)
    {
        foreach (var element in form.Elements)
        {
            var (name, value) = element switch
            {
                IHtmlInputElement { Type: "file" } => (null, null),
                IHtmlInputElement { Type: "checkbox", IsChecked: false } => (null, null),
                IHtmlInputElement input => (input.Name, input.Value),
                IHtmlSelectElement select => (select.Name, select.Value),
                IHtmlTextAreaElement area => (area.Name, area.Value),
                _ => (null, null)
            };
            if (!string.IsNullOrEmpty(name))
            {
                yield return new(name, value ?? "");
            }
        }
    }

    private static MultipartFormDataContent Multipart(
        IEnumerable<KeyValuePair<string, string>> fields, IEnumerable<(string Name, Attachment File)> files)
    {
        var content = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
        {
            content.Add(new StringContent(value), name);
        }
        foreach (var (name, file) in files)
        {
            content.Add(new StringContent(file.Contents), name, file.Name);
        }
        return content;
    }

    private static string Clean(string? text) =>
        string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
