using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CIDM4390Final.Auth;

/// <summary>Checks a username and password against the stored Users.</summary>
public class UserCredentials(AppDbContext db, IPasswordHasher<User> hasher)
{
    /// <summary>The User these credentials belong to, or <c>null</c> if they don't match one.</summary>
    public async Task<User?> CheckAsync(string username, string password)
    {
        var normalized = User.NormalizeUsername(username);
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedUsername == normalized);
        if (user is null)
        {
            return null;
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }
}
