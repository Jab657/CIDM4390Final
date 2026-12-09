using System.Net;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class InvalidCredentialsTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string AuthCookieName = ".AspNetCore.Cookies";

    [Fact]
    public async Task A_wrong_password_re_shows_the_login_page_with_the_invalid_credentials_message()
    {
        await factory.AddUserAsync("frank", "frank-password-1", Role.Standard);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("frank", "not-franks-password");

        await AssertRejectedAsync(response);
        await AssertStillSignedOutAsync(client);
    }

    [Fact]
    public async Task An_unknown_username_re_shows_the_login_page_with_the_same_message()
    {
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("nobody-by-this-name", "any-password-1");

        await AssertRejectedAsync(response);
        await AssertStillSignedOutAsync(client);
    }

    [Theory]
    [InlineData("grace", "graces-wrong-password-7")]
    [InlineData("unknown-heidi", "heidis-guess-password-7")]
    public async Task A_failed_login_is_logged_with_the_username_and_never_the_password(
        string username, string password)
    {
        await factory.AddUserAsync("grace", "grace-password-1", Role.Standard);
        var client = factory.CreateCookieClient();

        await client.SignInAsync(username, password);

        var logs = factory.Logs.Messages;
        // Logs are shared across this class's tests, so match this test's own username exactly.
        Assert.Contains($"Warning: Failed login for username {username}", logs);
        Assert.DoesNotContain(logs, m => m.Contains(password));
    }

    private static async Task AssertRejectedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Log in</h1>", html);
        Assert.Contains("Invalid username or password.", html);
        var cookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];
        Assert.DoesNotContain(cookies, c => c.StartsWith(AuthCookieName));
    }

    private static async Task AssertStillSignedOutAsync(HttpClient client)
    {
        foreach (var portal in new[] { "/User", "/Admin" })
        {
            var response = await client.GetAsync(portal);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.StartsWith("/Account/Login", response.Headers.Location?.PathAndQuery);
        }
    }
}
