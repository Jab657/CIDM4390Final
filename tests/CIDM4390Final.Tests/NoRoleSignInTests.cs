using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class NoRoleSignInTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string AuthCookieName = ".AspNetCore.Cookies";

    [Fact]
    public async Task A_User_with_no_Role_stays_on_the_login_page_and_is_told_to_contact_an_administrator()
    {
        await factory.AddUserAsync("ivan", "ivan-password-1", role: null);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("ivan", "ivan-password-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Log in</h1>", html);
        Assert.Contains("Your account does not have a role assigned. Please contact an administrator.", html);
        Assert.DoesNotContain("Invalid username or password.", html);
        var cookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];
        Assert.DoesNotContain(cookies, c => c.StartsWith(AuthCookieName));

        foreach (var portal in new[] { "/User", "/Admin" })
        {
            var portalResponse = await client.GetAsync(portal);
            Assert.Equal(HttpStatusCode.Redirect, portalResponse.StatusCode);
            Assert.StartsWith("/Account/Login", portalResponse.Headers.Location?.PathAndQuery);
        }
    }

    [Fact]
    public async Task A_no_Role_sign_in_is_logged_as_a_warning_with_the_username()
    {
        await factory.AddUserAsync("judy", "judy-password-1", role: null);
        var client = factory.CreateCookieClient();

        await client.SignInAsync("judy", "judy-password-1");

        Assert.Contains("Warning: Sign-in refused for username judy: the User has no Role", factory.Logs.Messages);
    }

    [Fact]
    public async Task The_Development_no_Role_test_User_is_added_at_startup_and_is_turned_away()
    {
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var username = config["DevelopmentUsers:NoRole:Username"];
        var password = config["DevelopmentUsers:NoRole:Password"];
        Assert.False(string.IsNullOrEmpty(username));
        Assert.False(string.IsNullOrEmpty(password));
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync(username, password);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Your account does not have a role assigned. Please contact an administrator.", html);
    }
}
