using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CIDM4390Final.Data;

/// <summary>
/// Prepares the database when the app starts in Development: applies migrations, then adds
/// the test accounts listed under <c>DevelopmentUsers</c> in configuration if they are missing.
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

        await AddIfMissingAsync(db, hasher, config.GetSection("DevelopmentUsers:Standard"), Role.Standard);
        await db.SaveChangesAsync();
    }

    private static async Task AddIfMissingAsync(
        AppDbContext db, IPasswordHasher<User> hasher, IConfigurationSection account, Role? role)
    {
        var username = Required(account, "Username");
        var password = Required(account, "Password");

        var normalized = User.NormalizeUsername(username);
        if (await db.Users.AnyAsync(u => u.NormalizedUsername == normalized))
        {
            return;
        }

        var user = new User(username, role);
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
    }

    private static string Required(IConfigurationSection account, string key) =>
        account[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Development configuration is missing '{account.Path}:{key}', needed to add the test account.");
}
