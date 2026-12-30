using Sidio.Sitemap.AspNetCore.Middleware;
using Sidio.Sitemap.Core;

namespace Amichiamoci.App.Services;

/// <summary>Adds the page of each tournament and parish to the sitemap, which finds only the pages with a fixed address by itself.</summary>
public sealed class EditionSitemapNodes(IApiClient api, LinkGenerator links) : ICustomSitemapNodeProvider
{
    public IEnumerable<SitemapNode> GetNodes()
    {
        // The library has no asynchronous version of this method.
        var tournaments = api.Tournaments(CancellationToken.None);
        var edition = api.Edition(CancellationToken.None);
        Task.WhenAll(tournaments, edition).GetAwaiter().GetResult();
        return
        [
            .. tournaments.Result.Select(tournament => Node("Tournament", tournament.Id)),
            .. edition.Result.Parishes.Select(parish => Node("Parish", parish.Id))
        ];
    }

    private SitemapNode Node(string action, int id) =>
        SitemapNode.Create(links.GetPathByAction(action, "Competition", new { id }))!;
}
