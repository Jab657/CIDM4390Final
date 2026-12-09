using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CIDM4390Final.Auth;

/// <summary>Checks a username and password against the stored Users.</summary>
public class UserCredentials(AppDbContext db, IPasswordHasher<User> hasher)
{
    private static readonly User DummyUser = new("dummy", role: null);

    // A fixed hash in PasswordHasher's V3 format with its default settings (PBKDF2-HMAC-SHA512, 100,000 iterations),
    // so checking it costs the same as checking a real hash, from the very first request.
    // If the hasher's settings change, regenerate this to match.
    private const string DummyHash =
        "AQAAAAIAAYagAAAAEAfD1SeGU59R6i2UY1wyv4hz2Cgl+wBKrQYCnoAevZgNRpPIhdKMnW+eJj5M7+6asQ==";

    /// <summary>
    /// The User these credentials belong to, or <c>null</c> if they don't match one.
    /// An unknown username still runs a full password check, so timing does not reveal which usernames exist.
    /// </summary>
    public async Task<User?> CheckAsync(string username, string password)
    {
        var normalized = User.NormalizeUsername(username);
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedUsername == normalized);
        if (user is null)
        {
            hasher.VerifyHashedPassword(DummyUser, DummyHash, password);
            return null;
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }
}
