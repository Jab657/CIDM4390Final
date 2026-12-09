using System.Net;
using CIDM4390Final.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class AdminSignInTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Signing_in_with_valid_Admin_credentials_redirects_to_the_Admin_Portal_Dashboard()
    {
        await factory.AddUserAsync("frank", "frank-password-1", Role.Admin);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("frank", "frank-password-1");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_Development_Admin_test_User_is_added_at_startup_and_can_sign_in()
    {
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var username = config["DevelopmentUsers:Admin:Username"];
        var password = config["DevelopmentUsers:Admin:Password"];
        Assert.False(string.IsNullOrEmpty(username));
        Assert.False(string.IsNullOrEmpty(password));
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync(username, password);

        Assert.Equal("/Admin", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_Admin_Portal_Dashboard_greets_the_User_and_shows_their_Role()
    {
        await factory.AddUserAsync("Grace", "grace-password-1", Role.Admin);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("Grace", "grace-password-1");

        var dashboard = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var html = await dashboard.Content.ReadAsStringAsync();
        Assert.Contains("Admin Portal", html);
        Assert.Contains("Hello, Grace!", html);
        Assert.Contains("Role: Admin", html);
    }
}
