using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CIDM4390Final.Tests;

/// <summary>
/// Runs the real app in memory against its own throwaway SQLite database file and Claim data folder.
/// Each instance gets fresh ones, which are deleted when the factory is disposed.
/// Share one per test class with <c>IClassFixture&lt;AppFactory&gt;</c>.
/// </summary>
public class AppFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"cidm4390-tests-{Guid.NewGuid():N}.db");

    /// <summary>This factory's own Claim data folder (claims file and stored documents), deleted on dispose.</summary>
    public string ClaimDataFolder { get; } =
        Path.Combine(Path.GetTempPath(), $"cidm4390-tests-claims-{Guid.NewGuid():N}");

    // Pooling=False so no pooled connection keeps the file locked when Dispose deletes it (Windows).
    private string ConnectionString => $"Data Source={_databasePath};Pooling=False";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting is visible to Program.cs before Build(), unlike ConfigureAppConfiguration.
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting(TuitionClaimStore.DataFolderSetting, ClaimDataFolder);
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    /// <summary>
    /// The app's clock. It stands still; set it to put "now" inside or outside a date rule.
    /// The cookie's 30-minute idle timeout also reads it, since sign-in falls back to the app's <see cref="TimeProvider"/>.
    /// </summary>
    public TestClock Clock { get; } = new();

    /// <summary>Everything the app has logged since this factory started.</summary>
    public LogCapture Logs { get; } = new();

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
    /// Without <paramref name="employment"/>, an employee profile records only the employee ID and name.
    /// </summary>
    public async Task AddUserAsync(
        string username,
        string password,
        Role? role,
        string? employeeId = null,
        string? employeeName = null,
        EmploymentDetails? employment = null)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        await DevelopmentData.AddUserIfMissingAsync(
            db, hasher, username, password, role, employeeId, employeeName, employment);
    }

    /// <summary>
    /// Records new employment details on an existing User's employee profile, as HR Benefits would.
    /// Setup only: the app has no screen for changing a profile.
    /// </summary>
    public async Task SetEmploymentAsync(string username, EmploymentDetails employment)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var normalized = User.NormalizeUsername(username);
        var user = await db.Users.SingleAsync(u => u.NormalizedUsername == normalized);
        user.SetEmployment(employment);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// A complete employee profile that passes every eligibility rule for any term starting after 2020:
    /// hired long ago, active and full-time.
    /// </summary>
    public static EmploymentDetails EligibleEmployment { get; } =
        new(new DateOnly(2015, 1, 5), IsActive: true, IsFullTime: true, "Testing", "Test Manager");

    /// <summary>
    /// Adds an Employee (a Standard User with an employee record) with this employee profile, or
    /// <see cref="EligibleEmployment"/> when none is given, and returns a client signed in as them.
    /// </summary>
    public async Task<HttpClient> SignedInEmployeeAsync(
        string username, string employeeId, string employeeName, EmploymentDetails? employment = null)
    {
        await AddUserAsync(
            username, $"{username}-password-1", Role.Standard, employeeId, employeeName, employment ?? EligibleEmployment);
        var client = CreateCookieClient();
        await client.SignInAsync(username, $"{username}-password-1");
        return client;
    }

    /// <summary>
    /// Attaches a Proof of payment and a Completion record to a complete Draft and submits it, sending it to
    /// manager review. A setup shortcut for tests that need a Claim that is no longer a Draft, whatever fields it was
    /// saved with; Submit itself is tested through the form in <see cref="SubmitAClaimTests"/>.
    /// </summary>
    public async Task SubmitDraftAsync(string claimId)
    {
        var store = Services.GetRequiredService<TuitionClaimStore>();
        foreach (var kind in new[] { "Payment", "Completion" })
        {
            using var file = new MemoryStream("%PDF-1.4 test"u8.ToArray());
            await store.AddEvidenceAsync(claimId, kind, $"{kind}.pdf", file, file.Length, "Test setup");
        }
        await store.SubmitAsync(claimId, "Test setup");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            File.Delete(_databasePath);
            if (Directory.Exists(ClaimDataFolder))
            {
                Directory.Delete(ClaimDataFolder, recursive: true);
            }
        }
    }
}
