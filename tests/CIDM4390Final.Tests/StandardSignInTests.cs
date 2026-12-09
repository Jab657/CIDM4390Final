using System.Net;
using CIDM4390Final.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class StandardSignInTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Signing_in_with_valid_Standard_credentials_redirects_to_the_User_Portal_Dashboard()
    {
        await factory.AddUserAsync("bob", "bob-password-1", Role.Standard);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("bob", "bob-password-1");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/User", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_Development_Standard_test_account_is_added_at_startup_and_can_sign_in()
    {
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var username = config["DevelopmentUsers:Standard:Username"];
        var password = config["DevelopmentUsers:Standard:Password"];
        Assert.False(string.IsNullOrEmpty(username));
        Assert.False(string.IsNullOrEmpty(password));
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync(username, password);

        Assert.Equal("/User", response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("Alice")]
    [InlineData("alice")]
    [InlineData("ALICE")]
    public async Task Usernames_match_regardless_of_letter_case(string typedUsername)
    {
        await factory.AddUserAsync("Alice", "alice-password-1", Role.Standard);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync(typedUsername, "alice-password-1");

        Assert.Equal("/User", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_User_Portal_Dashboard_greets_the_User_and_shows_their_Role()
    {
        await factory.AddUserAsync("Carol", "carol-password-1", Role.Standard);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("Carol", "carol-password-1");

        var dashboard = await client.GetAsync("/User");

        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var html = await dashboard.Content.ReadAsStringAsync();
        Assert.Contains("Hello, Carol!", html);
        Assert.Contains("Role: Standard", html);
    }
}
