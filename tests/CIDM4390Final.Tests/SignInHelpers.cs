using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace CIDM4390Final.Tests;

public static partial class SignInHelpers
{
    /// <summary>
    /// Loads the login page, then submits it the way a browser would: to the form's action
    /// (or, without one, back to the page's own URL, query string included), antiforgery token included.
    /// Returns the response to the "Log In" post without following any redirect.
    /// With a <paramref name="returnUrl"/>, uses the login page the app sends a logged-out visitor to
    /// when they ask for that URL.
    /// </summary>
    public static async Task<HttpResponseMessage> SignInAsync(
        this HttpClient client, string username, string password, string? returnUrl = null)
    {
        var loginPath = returnUrl is null
            ? "/Account/Login"
            : QueryHelpers.AddQueryString("/Account/Login", "ReturnUrl", returnUrl);
        var loginPage = await client.GetStringAsync(loginPath);
        var token = AntiforgeryToken().Match(loginPage).Groups[1].Value;
        var action = LoginFormAction(loginPage);
        var postTo = action.Success ? WebUtility.HtmlDecode(action.Groups[1].Value) : loginPath;

        return await client.PostAsync(postTo, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Username"] = username,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token,
        }));
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();

    // The opening tag of the form that holds the Username field, so other forms on the page are skipped.
    private static Match LoginFormAction(string page) =>
        LoginFormOpeningTag().Match(page) is { Success: true } form
            ? ActionAttribute().Match(form.Groups[1].Value)
            : Match.Empty;

    [GeneratedRegex("""<form\b([^>]*)>(?:(?!</form>).)*?name="Username"(?=[\s/>])""", RegexOptions.Singleline)]
    private static partial Regex LoginFormOpeningTag();

    [GeneratedRegex("""\baction=["']([^"']*)""")]
    private static partial Regex ActionAttribute();
}
