using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// The new Claim form: an Employee fills it in and saves it as a Draft, or submits it. When the form is shown again
/// after the Draft was saved (a file was refused, or Submit failed), it carries the Draft's identifier so the next
/// post updates that Draft.
/// </summary>
public class NewModel(
    EmployeeDirectory employees,
    TuitionClaimStore claims,
    EmployeePortalService portalService) : ClaimFormPage(employees, claims, portalService)
{
    /// <summary>The identifier of the Draft this form already saved, if any. Only the Employee's own Draft is accepted.</summary>
    [BindProperty]
    public string? DraftId { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        await FindEmployeeAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? action)
    {
        if (!await FindEmployeeAsync())
        {
            return Page();
        }

        if (!string.IsNullOrEmpty(DraftId))
        {
            Draft = await OwnDraftAsync(DraftId);
            if (Draft is null)
            {
                return NotFound();
            }
        }

        return await PostAsync(action);
    }
}
