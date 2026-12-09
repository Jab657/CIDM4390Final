using System.Net;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class SessionTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task The_auth_cookie_lasts_only_while_the_browser_is_open()
    {
        await factory.AddUserAsync("sid", "sid-password-1", Role.Standard);
        var client = factory.CreateCookieClient();

        var response = await client.SignInAsync("sid", "sid-password-1");

        var authCookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Cookies="));
        Assert.DoesNotContain("expires=", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("max-age=", authCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_session_ends_after_30_minutes_without_a_request()
    {
        var (client, clock) = await SignedInWithClockAsync("sue");

        clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/User")).StatusCode);

        clock.Advance(TimeSpan.FromMinutes(31));
        var response = await client.GetAsync("/User");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task Every_request_resets_the_30_minute_timer()
    {
        var (client, clock) = await SignedInWithClockAsync("sol");

        // A request early in the session still restarts the full 30 minutes.
        clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/User")).StatusCode);
        clock.Advance(TimeSpan.FromMinutes(29));

        // 34 minutes since sign-in, but only 29 since the last request.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/User")).StatusCode);
    }

    private async Task<(HttpClient Client, ManualClock Clock)> SignedInWithClockAsync(string username)
    {
        var clock = new ManualClock(DateTimeOffset.UtcNow);
        var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<CookieAuthenticationOptions>(
                CookieAuthenticationDefaults.AuthenticationScheme, options => options.TimeProvider = clock)));
        await factory.AddUserAsync(username, $"{username}-password-1", Role.Standard);
        var client = app.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = true });
        await client.SignInAsync(username, $"{username}-password-1");
        return (client, clock);
    }

    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
