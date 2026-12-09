using System.Net;
using System.Text.RegularExpressions;

namespace CIDM4390Final.Tests;

public static partial class ClaimFormHelpers
{
    public const string NewClaimPath = "/User/Claims/New";

    /// <summary>
    /// Loads the Claim form at <paramref name="formPath"/>, then posts these fields to it as multipart form data,
    /// the way a browser sends a form that can carry files, antiforgery token included.
    /// <paramref name="action"/> names the button pressed ("save" for Save draft).
    /// Returns the response to the post without following any redirect.
    /// </summary>
    public static async Task<HttpResponseMessage> PostClaimFormAsync(
        this HttpClient client,
        IReadOnlyDictionary<string, string> fields,
        string action = "save",
        string formPath = NewClaimPath)
    {
        var token = AntiforgeryTokenIn(await client.GetStringAsync(formPath));

        var content = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
        {
            content.Add(new StringContent(value), name);
        }
        content.Add(new StringContent(action), "action");
        content.Add(new StringContent(token), "__RequestVerificationToken");

        return await client.PostAsync(formPath, content);
    }

    /// <summary>Follows a redirect response to the page it points at and returns that page's HTML.</summary>
    public static async Task<string> FollowAsync(this HttpClient client, HttpResponseMessage redirect)
    {
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        var location = redirect.Headers.Location!;
        return await client.GetStringAsync(location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString);
    }

    /// <summary>The antiforgery token in a rendered form.</summary>
    public static string AntiforgeryTokenIn(string page) => AntiforgeryToken().Match(page).Groups[1].Value;

    /// <summary>The Claim References (TR-####) listed in the Dashboard's history table.</summary>
    public static List<string> HistoryReferences(string dashboard) =>
        HistoryReference().Matches(dashboard).Select(match => match.Groups[1].Value).ToList();

    [GeneratedRegex("""<span class="font-monospace">(TR-\d{4,})</span>""")]
    private static partial Regex HistoryReference();

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();
}
