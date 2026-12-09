using CIDM4390Final.Auth;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// The Claim form for a Draft the Employee saved earlier. Saving again updates the same Draft.
/// Any Claim that is not one of the signed-in Employee's Drafts is not found.
/// </summary>
public class EditModel(EmployeeDirectory employees, TuitionClaimStore claims) : PageModel
{
    /// <summary>What the Employee typed. Holds no employee identifier: the Claim's owner never changes.</summary>
    [BindProperty]
    public ClaimForm Input { get; set; } = new();

    /// <summary>The signed-in Employee, or <c>null</c> when the Standard User has no employee record.</summary>
    public Employee? Employee { get; private set; }

    /// <summary>The Draft's Reference (TR-####).</summary>
    public string Reference { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync(string id)
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        if (Employee is null)
        {
            return Page();
        }

        if (await OwnDraftAsync(id, Employee) is not { } draft)
        {
            return NotFound();
        }

        Reference = draft.Reference;
        Input = ClaimForm.FromClaim(draft);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, string? action)
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        if (Employee is null)
        {
            return Page();
        }

        if (await OwnDraftAsync(id, Employee) is not { } draft)
        {
            return NotFound();
        }

        Reference = draft.Reference;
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

        // Same Id, so the store updates this Draft in place; its owner, Reference and documents are kept.
        var claim = Input.ToClaim();
        claim.Id = draft.Id;
        TuitionClaim saved;
        try
        {
            saved = await claims.SaveDraftAsync(claim, Employee.Name);
        }
        catch (InvalidOperationException error)
        {
            if (await OwnDraftAsync(id, Employee) is null)
            {
                // Submitted since the check above: it is no longer a Draft.
                return NotFound();
            }

            // A rule the Claim store enforces that the form's own checks did not catch.
            ModelState.AddModelError("", error.Message);
            return Page();
        }

        ClaimBanner.Show(TempData, $"Draft {saved.Reference} saved.");
        return RedirectToPage("/User/Index");
    }

    /// <summary>The Claim with this identifier if it is a Draft filed under this Employee; otherwise <c>null</c>.</summary>
    /// <remarks>Employee IDs match ignoring case, as they do for the history.</remarks>
    private async Task<TuitionClaim?> OwnDraftAsync(string id, Employee employee) =>
        await claims.GetClaimAsync(id) is { Status: ClaimStatus.Draft } claim &&
        string.Equals(claim.EmployeeId, employee.EmployeeId, StringComparison.OrdinalIgnoreCase)
            ? claim
            : null;
}
