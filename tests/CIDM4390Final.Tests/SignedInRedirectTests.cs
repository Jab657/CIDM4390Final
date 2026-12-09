using System.Net;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class SignedInRedirectTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Theory]
    [InlineData("alba", Role.Admin, "/Account/Login", "/Admin")]
    [InlineData("alba", Role.Admin, "/", "/Admin")]
    [InlineData("stu", Role.Standard, "/Account/Login", "/User")]
    [InlineData("stu", Role.Standard, "/", "/User")]
    public async Task A_signed_in_User_who_opens_the_login_page_or_home_page_is_sent_to_their_own_Dashboard(
        string username, Role role, string page, string dashboard)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", role);
        var client = factory.CreateCookieClient();
        await client.SignInAsync(username, $"{username}-password-1");

        var response = await client.GetAsync(page);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(dashboard, response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task A_visitor_who_is_not_signed_in_and_opens_the_home_page_ends_up_on_the_login_page()
    {
        var client = factory.CreateCookieClient();

        var landed = await client.GetFollowingRedirectsAsync("/");

        Assert.Equal("/Account/Login", landed.FinalPath);
        Assert.Equal(HttpStatusCode.OK, landed.FinalStatus);
        Assert.Contains("Log in", landed.FinalBody);
    }
}
