using System.Net;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.WebUtilities;

namespace CIDM4390Final.Tests;

public class ReturnUrlTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Admin/Index?tab=1")]
    [InlineData("/User")]
    [InlineData("/User/Index?tab=1")]
    public async Task A_visitor_who_is_not_signed_in_is_sent_to_the_login_page_which_remembers_the_URL_they_asked_for(
        string requested)
    {
        var client = factory.CreateCookieClient();

        var response = await client.GetAsync(requested);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        var pathAndQuery = location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
        Assert.StartsWith("/Account/Login?", pathAndQuery);
        var query = QueryHelpers.ParseQuery(pathAndQuery[pathAndQuery.IndexOf('?')..]);
        Assert.Equal(requested, query["ReturnUrl"].ToString());
    }

    [Theory]
    [InlineData("ann", Role.Admin, "/Admin/Index")]
    [InlineData("ann", Role.Admin, "/admin/index?tab=1")]
    [InlineData("sam", Role.Standard, "/User/Index")]
    [InlineData("sam", Role.Standard, "/User?tab=1#top")]
    public async Task After_signing_in_a_return_URL_inside_the_Users_own_Portal_is_honoured(
        string username, Role role, string returnUrl)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", role);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync(username, $"{username}-password-1", returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(returnUrl, response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("oli", Role.Admin, "/User/Index", "/Admin")]
    [InlineData("pat", Role.Standard, "/Admin/Index", "/User")]
    [InlineData("pat", Role.Standard, "/admin", "/User")]
    public async Task After_signing_in_a_return_URL_in_the_other_Portal_is_ignored_and_the_User_lands_on_their_own_Dashboard(
        string username, Role role, string returnUrl, string dashboard)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", role);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync(username, $"{username}-password-1", returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(dashboard, response.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("https://evil.example/User")]
    [InlineData("//evil.example/User")]
    [InlineData("/\\evil.example/User")]
    [InlineData("x/User")]
    [InlineData("/User/../Admin")]
    [InlineData("/User/%2e%2e/Admin")]
    [InlineData("/Privacy")]
    [InlineData("")]
    public async Task After_signing_in_an_outside_or_non_local_return_URL_is_ignored_and_the_User_lands_on_their_own_Dashboard(
        string returnUrl)
    {
        await factory.AddUserAsync("quinn", "quinn-password-1", Role.Standard);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("quinn", "quinn-password-1", returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/User", response.Headers.Location?.OriginalString);
    }
}
