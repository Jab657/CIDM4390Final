using CIDM4390Final.Domain;

namespace CIDM4390Final.Auth;

/// <summary>Where each Portal lives in the app.</summary>
public static class PortalPaths
{
    /// <summary>The URL of the Portal's Dashboard (the index page of its folder).</summary>
    public static string Dashboard(Portal portal) => portal switch
    {
        Portal.Admin => "/Admin",
        Portal.User => "/User",
        _ => throw new ArgumentOutOfRangeException(nameof(portal), portal, null),
    };
}
