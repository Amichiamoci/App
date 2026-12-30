using Amichiamoci.App.Services;

namespace Amichiamoci.Tests.Services;

public class EventDescriptionTests
{
    [Theory]
    [InlineData("**Menu** fisso", "<strong>Menu</strong>")]
    [InlineData("[sito](https://example.org)", "<a href=\"https://example.org\">sito</a>")]
    [InlineData("<ada@example.org>", "href=\"mailto:ada@example.org\"")]
    public void MarkdownIsRendered(string markdown, string html) =>
        Assert.Contains(html, EventDescription.Render(markdown).Value);

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("[x](javascript:alert(1))")]
    [InlineData("[x](data:text/html,alert)")]
    [InlineData("<javascript:alert(1)>")]
    [InlineData("![x](javascript:alert(1))")]
    public void MarkdownCannotRunScripts(string markdown) =>
        Assert.DoesNotMatch("<script|<img src=x|(href|src)=\"(javascript|data)", EventDescription.Render(markdown).Value);
}
