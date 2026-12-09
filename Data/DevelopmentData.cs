using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CIDM4390Final.Data;

/// <summary>
/// Prepares the database when the app starts in Development: applies migrations, then adds
/// the test Users listed under <c>DevelopmentUsers</c> in configuration if they are missing, with complete
/// employee profiles for the Employees among them.
/// </summary>
public static class DevelopmentData
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await db.Database.MigrateAsync();

        var admin = config.GetSection("DevelopmentUsers:Admin");
        await AddUserIfMissingAsync(db, hasher, Required(admin, "Username"), Required(admin, "Password"), Role.Admin);

        var standard = config.GetSection("DevelopmentUsers:Standard");
        await AddUserIfMissingAsync(
            db,
            hasher,
            Required(standard, "Username"),
            Required(standard, "Password"),
            Role.Standard,
            standard["EmployeeId"],
            standard["EmployeeName"],
            EmploymentFrom(standard));

        var noRole = config.GetSection("DevelopmentUsers:NoRole");
        await AddUserIfMissingAsync(db, hasher, Required(noRole, "Username"), Required(noRole, "Password"), role: null);

        foreach (var employee in config.GetSection("DevelopmentUsers:Employees").GetChildren())
        {
            await AddUserIfMissingAsync(
                db,
                hasher,
                Required(employee, "Username"),
                Required(employee, "Password"),
                Role.Standard,
                employee["EmployeeId"],
                employee["EmployeeName"],
                EmploymentFrom(employee));
        }
    }

    /// <summary>
    /// Adds a User with this password, hashed the way sign-in checks it, unless a User with
    /// the same username (in any letter case) already exists. An existing User is given the employee record and
    /// the employment details they lack (no employee ID, or no hire date), so older databases catch up.
    /// </summary>
    public static async Task AddUserIfMissingAsync(
        AppDbContext db,
        IPasswordHasher<User> hasher,
        string username,
        string password,
        Role? role,
        string? employeeId = null,
        string? employeeName = null,
        EmploymentDetails? employment = null)
    {
        var normalized = User.NormalizeUsername(username);
        var existing = await db.Users.SingleOrDefaultAsync(u => u.NormalizedUsername == normalized);
        if (existing is not null)
        {
            if (existing.EmployeeId is null && !string.IsNullOrWhiteSpace(employeeId))
            {
                existing.SetEmployeeProfile(employeeId, employeeName);
            }

            if (existing.HireDate is null && employment?.HireDate is not null)
            {
                existing.SetEmployment(employment);
            }

            await db.SaveChangesAsync();
            return;
        }

        var user = new User(username, role, employeeId, employeeName);
        if (employment is not null)
        {
            user.SetEmployment(employment);
        }
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// The employment details configured for a test User, or <c>null</c> when none are. Unset fields take the
    /// User's defaults: no hire date, active, full-time, no department or manager.
    /// </summary>
    private static EmploymentDetails? EmploymentFrom(IConfigurationSection testUser)
    {
        var section = testUser.GetSection("Employment");
        if (!section.Exists())
        {
            return null;
        }

        var unrecorded = EmploymentDetails.Unrecorded;
        return new EmploymentDetails(
            section.GetValue<DateOnly?>("HireDate"),
            section.GetValue("IsActive", unrecorded.IsActive),
            section.GetValue("IsFullTime", unrecorded.IsFullTime),
            section["Department"] ?? unrecorded.Department,
            section["ManagerName"] ?? unrecorded.ManagerName);
    }

    private static string Required(IConfigurationSection testUser, string key) =>
        testUser[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Development configuration is missing '{testUser.Path}:{key}', needed to add the test User.");
}
