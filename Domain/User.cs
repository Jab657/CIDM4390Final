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

    /// <summary>The date the employee was hired, or <c>null</c> when it is not recorded (an incomplete profile).</summary>
    public DateOnly? HireDate { get; private set; }

    /// <summary>Whether the employee is currently employed.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>Whether the employee works full-time.</summary>
    public bool IsFullTime { get; private set; } = true;

    /// <summary>The department the employee works in.</summary>
    public string Department { get; private set; } = "";

    /// <summary>The name of the employee's manager.</summary>
    public string ManagerName { get; private set; } = "";

    /// <summary>The employment details recorded on this User's employee profile.</summary>
    public EmploymentDetails Employment => new(HireDate, IsActive, IsFullTime, Department, ManagerName);

    /// <summary>Records these employment details on the User's employee profile.</summary>
    public void SetEmployment(EmploymentDetails employment)
    {
        HireDate = employment.HireDate;
        IsActive = employment.IsActive;
        IsFullTime = employment.IsFullTime;
        Department = employment.Department.Trim();
        ManagerName = employment.ManagerName.Trim();
    }

    /// <summary>Assigns or clears the linked employee identifier and display name.</summary>
    public void SetEmployeeProfile(string? employeeId, string? employeeName)
    {
        EmployeeId = string.IsNullOrWhiteSpace(employeeId) ? null : employeeId.Trim();
        EmployeeName = string.IsNullOrWhiteSpace(employeeName) ? null : employeeName.Trim();
    }

    /// <summary>Usernames match regardless of letter case, so "Alice" and "alice" are the same User.</summary>
    public static string NormalizeUsername(string username) => username.ToLowerInvariant();
}
