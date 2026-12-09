using System.Text.RegularExpressions;

namespace CIDM4390Final.Tests;

public static partial class SignInHelpers
{
    /// <summary>
    /// Loads the login page, then submits it the way a browser would, antiforgery token included.
    /// Returns the response to the "Log In" post without following any redirect.
    /// </summary>
    public static async Task<HttpResponseMessage> SignInAsync(
        this HttpClient client, string username, string password)
    {
        var loginPage = await client.GetStringAsync("/Account/Login");
        var token = AntiforgeryToken().Match(loginPage).Groups[1].Value;

        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Username"] = username,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token,
        }));
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();
}
