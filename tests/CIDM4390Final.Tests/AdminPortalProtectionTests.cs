using System.Net;

namespace CIDM4390Final.Tests;

public class AdminPortalProtectionTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task A_visitor_who_is_not_signed_in_is_sent_to_the_login_page()
    {
        var client = factory.CreateCookieClient();

        var response = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location?.PathAndQuery);
    }
}
