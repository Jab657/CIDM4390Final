using System.Net;
using System.Text.RegularExpressions;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class AccessDeniedTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string Banner = ">Access denied.<";

    [Fact]
    public async Task A_Standard_User_opening_the_Admin_Portal_is_sent_to_the_User_Portal_Dashboard_with_Access_denied_shown_once()
    {
        await factory.AddUserAsync("kim", "kim-password-1", Role.Standard);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("kim", "kim-password-1");

        var landed = await client.GetFollowingRedirectsAsync("/Admin");

        Assert.Equal("/User", landed.FinalPath);
        Assert.Equal(HttpStatusCode.OK, landed.FinalStatus);
        Assert.Contains("<h1>User Portal</h1>", landed.FinalBody);
        Assert.Contains(Banner, landed.FinalBody);
        Assert.All(landed.RedirectBodies, body => Assert.DoesNotContain("Admin Portal", body));

        var nextLoad = await client.GetStringAsync("/User");
        Assert.DoesNotContain(Banner, nextLoad);
    }

    [Fact]
    public async Task An_Admin_opening_the_User_Portal_is_sent_to_the_Admin_Portal_Dashboard_with_Access_denied_shown_once()
    {
        await factory.AddUserAsync("leo", "leo-password-1", Role.Admin);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("leo", "leo-password-1");

        var landed = await client.GetFollowingRedirectsAsync("/User");

        Assert.Equal("/Admin", landed.FinalPath);
        Assert.Equal(HttpStatusCode.OK, landed.FinalStatus);
        Assert.Contains("<h1>Admin Portal</h1>", landed.FinalBody);
        Assert.Contains(Banner, landed.FinalBody);
        Assert.All(landed.RedirectBodies, body => Assert.DoesNotContain("User Portal", body));

        var nextLoad = await client.GetStringAsync("/Admin");
        Assert.DoesNotContain(Banner, nextLoad);
    }

    [Theory]
    [InlineData("mia", Role.Standard, "/Admin")]
    [InlineData("ned", Role.Admin, "/User")]
    public async Task Access_denied_is_logged_as_a_warning_with_the_username_Role_requested_path_and_time(
        string username, Role role, string requestedPath)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", role);
        var client = factory.CreateCookieClient();
        await client.SignInAsync(username, $"{username}-password-1");

        await client.GetFollowingRedirectsAsync(requestedPath);

        var pattern = new Regex(
            $@"^Warning: Access denied for username {username} with Role {role} requesting {Regex.Escape(requestedPath)} at (\S+)$");
        var match = Assert.Single(factory.Logs.Messages, m => pattern.IsMatch(m));
        var loggedAt = DateTimeOffset.Parse(pattern.Match(match).Groups[1].Value);
        Assert.InRange(loggedAt, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow);
    }
}
