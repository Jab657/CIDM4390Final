namespace CIDM4390Final.Domain;

/// <summary>Anyone with an account: a username, a password and at most one Role.</summary>
public class User
{
    // For EF Core.
    private User() { }

    public User(string username, Role? role, string? employeeId = null, string? employeeName = null)
    {
        Username = username;
        NormalizedUsername = NormalizeUsername(username);
        Role = role;
        SetEmployeeProfile(employeeId, employeeName);
    }

    public int Id { get; private set; }

    /// <summary>The username as the User chose it, for display.</summary>
    public string Username { get; private set; } = "";

    /// <summary>The lowercase copy of <see cref="Username"/> that sign-in looks up; unique in the database.</summary>
    public string NormalizedUsername { get; private set; } = "";

    public string PasswordHash { get; set; } = "";

    /// <summary>The User's Role, or <c>null</c> when they have none.</summary>
    public Role? Role { get; private set; }

    /// <summary>Optional employee identifier linking this account to employee self-service records.</summary>
    public string? EmployeeId { get; private set; }

    /// <summary>Optional display name for the linked employee.</summary>
    public string? EmployeeName { get; private set; }

    /// <summary>Assigns or clears the linked employee identifier and display name.</summary>
    public void SetEmployeeProfile(string? employeeId, string? employeeName)
    {
        EmployeeId = string.IsNullOrWhiteSpace(employeeId) ? null : employeeId.Trim();
        EmployeeName = string.IsNullOrWhiteSpace(employeeName) ? null : employeeName.Trim();
    }

    /// <summary>Usernames match regardless of letter case, so "Alice" and "alice" are the same User.</summary>
    public static string NormalizeUsername(string username) => username.ToLowerInvariant();
}
