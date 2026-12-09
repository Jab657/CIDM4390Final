using CIDM4390Final.Auth;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>The new Claim form: an Employee fills it in and saves it as a Draft.</summary>
public class NewModel(EmployeeDirectory employees, TuitionClaimStore claims) : PageModel
{
    /// <summary>What the Employee typed. Holds no employee identifier: the Claim's owner is always the signed-in Employee.</summary>
    [BindProperty]
    public ClaimForm Input { get; set; } = new();

    /// <summary>The signed-in Employee, or <c>null</c> when the Standard User has no employee record.</summary>
    public Employee? Employee { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        if (Employee is null || !ModelState.IsValid)
        {
            return Page();
        }

        var claim = Input.ToClaim();
        claim.EmployeeId = Employee.EmployeeId;
        claim.EmployeeName = Employee.Name;
        var saved = await claims.SaveDraftAsync(claim, Employee.Name);

        ClaimBanner.Show(TempData, $"Draft {saved.Reference} saved.");
        return RedirectToPage("/User/Index");
    }
}
