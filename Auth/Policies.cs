using CIDM4390Final.Domain;

namespace CIDM4390Final.Auth;

/// <summary>Names of the authorization policies that guard each Portal folder.</summary>
public static class Policies
{
    public const string Admin = nameof(Role.Admin);
    public const string Standard = nameof(Role.Standard);
}
