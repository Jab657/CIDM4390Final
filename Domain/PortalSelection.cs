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

    /// <summary>
    /// The Portal a local URL belongs to: <c>/Admin</c> and anything under it is the Admin Portal,
    /// <c>/User</c> and anything under it the User Portal (letter case ignored, as routing does).
    /// Returns <c>null</c> for anything else, including outside URLs, relative paths and any path
    /// a browser could resolve somewhere other than where it appears to point, such as one with
    /// <c>..</c>, a backslash or a percent-escape. The whole URL must be printable ASCII, so it can
    /// go into a redirect's Location header as it is.
    /// </summary>
    public static Portal? PortalAt(string? url)
    {
        if (url is null || !url.StartsWith('/') || !url.All(IsPrintableAscii))
        {
            return null;
        }

        var end = url.IndexOfAny(['?', '#']);
        var path = end < 0 ? url : url[..end];
        if (!path.All(IsPlainPathChar))
        {
            return null;
        }

        var firstSegment = path.Split('/')[1];
        foreach (var portal in Enum.GetValues<Portal>())
        {
            if (string.Equals(firstSegment, portal.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return portal;
            }
        }

        return null;
    }

    private static bool IsPrintableAscii(char c) => c is > ' ' and < '\x7F';

    private static bool IsPlainPathChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '/' or '-' or '_';
}
