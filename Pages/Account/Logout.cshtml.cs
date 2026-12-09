using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.Account;

/// <summary>
/// Ends the session. POST only, and Razor Pages checks the antiforgery token on every POST,
/// so another site can't log a User out by linking or posting here.
/// </summary>
public class LogoutModel : PageModel
{
    public IActionResult OnGet() => StatusCode(StatusCodes.Status405MethodNotAllowed);

    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync();
        return Redirect("/Account/Login");
    }
}
