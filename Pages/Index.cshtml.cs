using CIDM4390Final.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages;

/// <summary>The home page has nothing of its own: it sends a signed-in User to their Dashboard and anyone else to log in.</summary>
public class IndexModel : PageModel
{
    public IActionResult OnGet() =>
        Redirect(SignedInUser.DashboardOf(User) ?? "/Account/Login");
}
