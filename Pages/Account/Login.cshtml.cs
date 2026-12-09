using System.Security.Claims;
using CIDM4390Final.Auth;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.Account;

public class LoginModel(UserCredentials credentials) : PageModel
{
    [BindProperty]
    public string Username { get; set; } = "";

    [BindProperty]
    public string Password { get; set; } = "";

    public string? ErrorMessage { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await credentials.CheckAsync(Username, Password);
        var portal = PortalSelection.PortalFor(user?.Role);
        if (user is null || portal is null)
        {
            // Interim: ticket 04 adds the dummy-hash timing check and logging for bad credentials,
            // and ticket 05 gives a User with no Role their own message. Neither gets a cookie.
            ErrorMessage = "Invalid username or password.";
            return Page();
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role!.Value.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));

        return Redirect(PortalPaths.Dashboard(portal.Value));
    }
}
