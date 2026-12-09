using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CIDM4390Final.Tests;

/// <summary>
/// Runs the real app in memory against its own throwaway SQLite database file.
/// Each instance gets a fresh file, which is deleted when the factory is disposed.
/// Share one per test class with <c>IClassFixture&lt;AppFactory&gt;</c>.
/// </summary>
public class AppFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"cidm4390-tests-{Guid.NewGuid():N}.db");

    // Pooling=False so no pooled connection keeps the file locked when Dispose deletes it (Windows).
    private string ConnectionString => $"Data Source={_databasePath};Pooling=False";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting is visible to Program.cs before Build(), unlike ConfigureAppConfiguration.
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
    }

    /// <summary>
    /// A client that keeps cookies between requests and does not follow redirects,
    /// so tests can assert on redirect locations and on sign-in state.
    /// </summary>
    public HttpClient CreateCookieClient() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            File.Delete(_databasePath);
        }
    }
}
