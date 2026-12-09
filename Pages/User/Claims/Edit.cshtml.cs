using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// The Claim form for a Draft or returned Claim. Saving again updates the Claim in place.
/// Any Claim that is not an editable Claim of the signed-in Employee is not found.
/// </summary>
public class EditModel(
    EmployeeDirectory employees,
    TuitionClaimStore claims,
    EmployeePortalService portalService) : ClaimFormPage(employees, claims, portalService)
{
    public async Task<IActionResult> OnGetAsync(string id)
    {
        if (!await FindEmployeeAsync())
        {
            return Page();
        }

        Draft = await OwnDraftAsync(id);
        if (Draft is null)
        {
            return NotFound();
        }

        Input = ClaimForm.FromClaim(Draft);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, string? action)
    {
        if (!await FindEmployeeAsync())
        {
            return Page();
        }

        Draft = await OwnDraftAsync(id);
        return Draft is null ? NotFound() : await PostAsync(action);
    }
}
