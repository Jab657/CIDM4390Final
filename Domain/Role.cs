namespace CIDM4390Final.Domain;

/// <summary>
/// The single access level a User may have. "No Role" is <c>null</c>, not a member here.
/// </summary>
public enum Role
{
    Admin,
    Standard,
}
