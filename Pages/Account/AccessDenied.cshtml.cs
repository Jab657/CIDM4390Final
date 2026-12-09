using System.Security.Claims;
using CIDM4390Final.Auth;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.Account;

/// <summary>
/// The cookie login's access-denied path: where a signed-in User lands after asking for a Portal their Role does not allow.
/// This is the only place Access denied is logged.
/// </summary>
public class AccessDeniedModel(ILogger<AccessDeniedModel> logger) : PageModel
{
    public IActionResult OnGet(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            // Nobody signed in (someone opened this URL directly): there is no Portal to send them to.
            return Redirect("/Account/Login");
        }

        var role = Enum.TryParse<Role>(User.FindFirstValue(ClaimTypes.Role), out var parsed) ? parsed : (Role?)null;
        var portal = PortalSelection.PortalFor(role);
        if (portal is null)
        {
            // Can't happen today: a User with no Role is never signed in.
            return Redirect("/Account/Login");
        }

        logger.LogWarning(
            "Access denied for username {Username} with Role {Role} requesting {RequestedPath} at {Time:O}",
            User.Identity.Name, role, returnUrl, DateTimeOffset.UtcNow);
        AccessDeniedBanner.Show(TempData);
        return Redirect(PortalPaths.Dashboard(portal.Value));
    }
}
