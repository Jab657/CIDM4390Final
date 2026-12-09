using System.Net;

namespace CIDM4390Final.Tests;

/// <summary>The page a request finally landed on, and what each redirect along the way sent back.</summary>
public record RedirectChain(string FinalPath, HttpStatusCode FinalStatus, string FinalBody, IReadOnlyList<string> RedirectBodies);

public static class RedirectHelpers
{
    /// <summary>
    /// Requests the path and follows redirects one at a time (the client itself never follows them),
    /// so a test can see where it ended up and check that no redirect carried page content.
    /// </summary>
    public static async Task<RedirectChain> GetFollowingRedirectsAsync(this HttpClient client, string path)
    {
        var redirectBodies = new List<string>();
        for (var hops = 0; hops < 10; hops++)
        {
            var response = await client.GetAsync(path);
            var body = await response.Content.ReadAsStringAsync();
            if (response.StatusCode != HttpStatusCode.Redirect)
            {
                return new RedirectChain(path, response.StatusCode, body, redirectBodies);
            }

            redirectBodies.Add(body);
            var location = response.Headers.Location!;
            path = location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
        }

        throw new InvalidOperationException($"Too many redirects, last at {path}");
    }
}
