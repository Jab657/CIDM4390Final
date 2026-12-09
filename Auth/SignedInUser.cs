using System.Security.Claims;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Auth;

/// <summary>What the auth cookie says about the User making the request.</summary>
public static class SignedInUser
{
    /// <summary>The signed-in User's Role, or <c>null</c> when nobody is signed in or the cookie carries no Role.</summary>
    public static Role? RoleOf(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && Enum.TryParse<Role>(user.FindFirstValue(ClaimTypes.Role), out var role)
            ? role
            : null;

    /// <summary>The URL of the signed-in User's own Dashboard, or <c>null</c> when they have no Portal (or nobody is signed in).</summary>
    public static string? DashboardOf(ClaimsPrincipal user) =>
        PortalSelection.PortalFor(RoleOf(user)) is { } portal ? PortalPaths.Dashboard(portal) : null;
}
