using System.Security.Claims;
using CIDM4390Final.Auth;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.Account;

public class LoginModel(UserCredentials credentials, ILogger<LoginModel> logger) : PageModel
{
    private const string InvalidCredentialsMessage = "Invalid username or password.";
    private const string NoRoleMessage =
        "Your account does not have a role assigned. Please contact an administrator.";

    [BindProperty]
    public string Username { get; set; } = "";

    [BindProperty]
    public string Password { get; set; } = "";

    public string? ErrorMessage { get; private set; }

    public IActionResult OnGet() =>
        // Already signed in: no need to sign in again.
        SignedInUser.DashboardOf(User) is { } dashboard ? Redirect(dashboard) : Page();

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        var user = await credentials.CheckAsync(Username, Password);
        if (user is null)
        {
            // Username only: the password tried must never reach the logs.
            logger.LogWarning("Failed login for username {Username}", Username);
            ErrorMessage = InvalidCredentialsMessage;
            return Page();
        }

        var portal = PortalSelection.PortalFor(user.Role);
        if (portal is null)
        {
            // Valid credentials but nowhere to send them: no cookie, so no half-signed-in session.
            logger.LogWarning("Sign-in refused for username {Username}: the User has no Role", user.Username);
            ErrorMessage = NoRoleMessage;
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role!.Value.ToString()),
        };
        if (!string.IsNullOrWhiteSpace(user.EmployeeId))
        {
            claims.Add(new(AppClaimTypes.EmployeeId, user.EmployeeId));
        }
        if (!string.IsNullOrWhiteSpace(user.EmployeeName))
        {
            claims.Add(new(AppClaimTypes.EmployeeName, user.EmployeeName));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));

        // Only back into their own Portal: a return URL for anywhere else falls back to the Dashboard.
        return PortalSelection.PortalAt(returnUrl) is { } requested && PortalSelection.MayOpen(user.Role, requested)
            ? LocalRedirect(returnUrl!)
            : Redirect(PortalPaths.Dashboard(portal.Value));
    }
}
