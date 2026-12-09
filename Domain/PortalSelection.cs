namespace CIDM4390Final.Domain;

/// <summary>
/// The one place that decides which Portal belongs to which Role.
/// </summary>
public static class PortalSelection
{
    /// <summary>The Portal a User with this Role is sent to, or <c>null</c> when they have none.</summary>
    public static Portal? PortalFor(Role? role) => role switch
    {
        Role.Admin => Portal.Admin,
        Role.Standard => Portal.User,
        _ => null,
    };

    /// <summary>
    /// Whether a User with this Role may open the given Portal.
    /// Portals are strict: a Role may open only its own Portal.
    /// </summary>
    public static bool MayOpen(Role? role, Portal portal) => PortalFor(role) == portal;
}
