using System.Security.Claims;
using CIDM4390Final.Auth;
using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.EntityFrameworkCore;

namespace CIDM4390Final.Services;

/// <summary>A Standard User linked to an employee record: someone who can start a Claim. Carries their employee profile.</summary>
public sealed record Employee(string EmployeeId, string Name, EmploymentDetails Employment);

/// <summary>Finds the Employee behind the signed-in User, reading their employee record from the database.</summary>
public sealed class EmployeeDirectory(AppDbContext db)
{
    /// <summary>
    /// The signed-in User as an Employee, or <c>null</c> when nobody is signed in, the User is not a
    /// Standard User, or they have no employee record.
    /// </summary>
    public async Task<Employee?> SignedInEmployeeAsync(ClaimsPrincipal principal)
    {
        if (SignedInUser.RoleOf(principal) != Role.Standard || principal.Identity?.Name is not { } username)
        {
            return null;
        }

        var normalized = User.NormalizeUsername(username);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.NormalizedUsername == normalized);
        return user?.EmployeeId is { } employeeId
            ? new Employee(employeeId, user.EmployeeName ?? user.Username, user.Employment)
            : null;
    }
}
