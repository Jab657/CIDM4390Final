using System.Net;

namespace CIDM4390Final.Tests;

public class HomePageTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Home_page_responds_with_success()
    {
        var client = factory.CreateCookieClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
