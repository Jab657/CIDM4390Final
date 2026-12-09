using System.Net;
using System.Text.RegularExpressions;

namespace CIDM4390Final.Tests;

public static partial class ClaimFormHelpers
{
    public const string NewClaimPath = "/User/Claims/New";

    /// <summary>The start of every Draft's edit form address; the Claim's identifier follows.</summary>
    public const string EditClaimPathPrefix = "/User/Claims/Edit/";

    /// <summary>The Claim identifier at the end of an edit form address.</summary>
    public static string ClaimIdFrom(string editPath) => editPath[EditClaimPathPrefix.Length..];

    /// <summary>
    /// Posts these fields as Save draft to <paramref name="path"/> with an antiforgery token from some other page,
    /// for posting to a form the client cannot load. Returns the response without following any redirect.
    /// </summary>
    public static Task<HttpResponseMessage> PostWithTokenAsync(
        this HttpClient client, string path, string token, IReadOnlyDictionary<string, string> fields)
    {
        var content = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
        {
            content.Add(new StringContent(value), name);
        }
        content.Add(new StringContent("save"), "action");
        content.Add(new StringContent(token), "__RequestVerificationToken");
        return client.PostAsync(path, content);
    }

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

    /// <summary>
    /// The address the Dashboard's history links to from the row for this Reference, or <c>null</c> when that row
    /// has no link to an edit form.
    /// </summary>
    public static string? EditLinkFor(string dashboard, string reference)
    {
        var row = HistoryRow().Matches(dashboard)
            .Select(match => match.Value)
            .Single(row => row.Contains($"<span class=\"font-monospace\">{reference}</span>"));
        var link = EditLink().Match(row);
        return link.Success ? link.Groups[1].Value : null;
    }

    /// <summary>
    /// The value shown in the form's input named <paramref name="name"/>, HTML-decoded;
    /// <c>null</c> when there is no such input or it has no value.
    /// </summary>
    public static string? FieldValue(string page, string name)
    {
        var input = Regex.Match(page, $"""<input[^>]*\sname="{Regex.Escape(name)}"[^>]*>""");
        if (!input.Success)
        {
            return null;
        }
        var value = Regex.Match(input.Value, "\\svalue=\"([^\"]*)\"");
        return value.Success ? WebUtility.HtmlDecode(value.Groups[1].Value) : null;
    }

    [GeneratedRegex("""<tr>.*?</tr>""", RegexOptions.Singleline)]
    private static partial Regex HistoryRow();

    [GeneratedRegex("href=\"(" + EditClaimPathPrefix + "[^\"]+)\"")]
    private static partial Regex EditLink();

    [GeneratedRegex("""<span class="font-monospace">(TR-\d{4,})</span>""")]
    private static partial Regex HistoryReference();

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();
}
