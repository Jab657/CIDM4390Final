namespace CIDM4390Final.Domain;

/// <summary>
/// The part of an Employee's profile that the Claim eligibility rules read. A profile without a hire date is
/// incomplete: an Employee can still save a Draft, but cannot Submit until HR Benefits records it.
/// </summary>
public sealed record EmploymentDetails(
    DateOnly? HireDate,
    bool IsActive,
    bool IsFullTime,
    string Department,
    string ManagerName)
{
    /// <summary>What a User's profile holds before anything is recorded: no hire date, active and full-time.</summary>
    public static EmploymentDetails Unrecorded { get; } = new(null, IsActive: true, IsFullTime: true, "", "");
}
