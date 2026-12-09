using CIDM4390Final.Auth;
using CIDM4390Final.Models;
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

    public async Task<IActionResult> OnPostAsync(string? action)
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        if (Employee is null)
        {
            return Page();
        }

        if (Input.ApplyRowAction(action))
        {
            // Rows were added or removed: show the form again without saving. The old field values are
            // cleared so each row shows its own values after the rows shift.
            ModelState.Clear();
            return Page();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var claim = Input.ToClaim();
        claim.EmployeeId = Employee.EmployeeId;
        claim.EmployeeName = Employee.Name;
        TuitionClaim saved;
        try
        {
            saved = await claims.SaveDraftAsync(claim, Employee.Name);
        }
        catch (InvalidOperationException error)
        {
            // A rule the Claim store enforces that the form's own checks did not catch.
            ModelState.AddModelError("", error.Message);
            return Page();
        }

        ClaimBanner.Show(TempData, $"Draft {saved.Reference} saved.");
        return RedirectToPage("/User/Index");
    }
}
