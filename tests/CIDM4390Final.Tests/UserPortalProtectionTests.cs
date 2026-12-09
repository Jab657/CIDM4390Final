using System.Net;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class UserPortalProtectionTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task A_visitor_who_is_not_signed_in_is_sent_to_the_login_page()
    {
        var client = factory.CreateCookieClient();

        var response = await client.GetAsync("/User");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task A_signed_in_User_without_the_Standard_Role_does_not_get_the_Dashboard()
    {
        await factory.AddUserAsync("erin", "erin-password-1", Role.Admin);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("erin", "erin-password-1");

        var response = await client.GetAsync("/User");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("User Portal", await response.Content.ReadAsStringAsync());
    }
}
