using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

    /// <summary>
    /// Adds a User to this factory's database, with the password hashed the way the app hashes it.
    /// Does nothing if the username is already taken, so theory rows can share one User.
    /// Use a username unique to the test: the database is shared by every test in the class.
    /// </summary>
    public async Task AddUserAsync(string username, string password, Role? role)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        var normalized = User.NormalizeUsername(username);
        if (await db.Users.AnyAsync(u => u.NormalizedUsername == normalized))
        {
            return;
        }

        var user = new User(username, role);
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            File.Delete(_databasePath);
        }
    }
}
