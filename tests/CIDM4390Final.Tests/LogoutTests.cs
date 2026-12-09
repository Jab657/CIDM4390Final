using System.Net;
using System.Text.RegularExpressions;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public partial class LogoutTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Theory]
    [InlineData("lena", Role.Admin, "/Admin")]
    [InlineData("leo", Role.Standard, "/User")]
    public async Task The_header_shows_a_Log_out_button_when_signed_in(string username, Role role, string dashboard)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", role);
        var client = factory.CreateCookieClient();
        await client.SignInAsync(username, $"{username}-password-1");

        var page = await client.GetStringAsync(dashboard);

        Assert.True(LogoutForm().IsMatch(page), "Expected a Log out form posting to /Account/Logout");
    }

    [Fact]
    public async Task The_header_shows_no_Log_out_button_to_a_visitor_who_is_not_signed_in()
    {
        var client = factory.CreateCookieClient();

        var page = await client.GetStringAsync("/Account/Login");

        Assert.DoesNotContain("Log out", page);
    }

    [Theory]
    [InlineData("liam", Role.Admin, "/Admin")]
    [InlineData("lily", Role.Standard, "/User")]
    public async Task Logging_out_returns_the_User_to_the_login_page_and_Portal_URLs_then_redirect_to_login(
        string username, Role role, string dashboard)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", role);
        var client = factory.CreateCookieClient();
        await client.SignInAsync(username, $"{username}-password-1");
        var token = AntiforgeryToken().Match(await client.GetStringAsync(dashboard)).Groups[1].Value;

        var response = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);
        var loginPage = await client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, loginPage.StatusCode);
        foreach (var portal in new[] { "/Admin", "/User" })
        {
            var afterLogout = await client.GetAsync(portal);
            Assert.Equal(HttpStatusCode.Redirect, afterLogout.StatusCode);
            Assert.StartsWith("/Account/Login", afterLogout.Headers.Location?.PathAndQuery ?? afterLogout.Headers.Location?.OriginalString);
        }
    }

    [Fact]
    public async Task Logout_without_an_antiforgery_token_is_refused_and_the_User_stays_signed_in()
    {
        await factory.AddUserAsync("lou", "lou-password-1", Role.Standard);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("lou", "lou-password-1");

        var response = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/User")).StatusCode);
    }

    [Fact]
    public async Task Logout_by_GET_does_not_end_the_session()
    {
        await factory.AddUserAsync("lux", "lux-password-1", Role.Standard);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("lux", "lux-password-1");

        await client.GetAsync("/Account/Logout");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/User")).StatusCode);
    }

    [GeneratedRegex("""<form\b[^>]*action="/Account/Logout"[^>]*>(?:(?!</form>).)*Log out""", RegexOptions.Singleline)]
    private static partial Regex LogoutForm();

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();
}
