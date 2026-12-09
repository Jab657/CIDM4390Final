using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// Read-only detail view for an Employee's own Claim, showing courses, work purpose,
/// documents, status, payment details, and history.
/// Any Claim not filed under the signed-in Employee is not found.
/// </summary>
public class DetailModel(
    EmployeeDirectory employees,
    TuitionClaimStore claims,
    EmployeePortalService portalService) : PageModel
{
    public Employee? Employee { get; private set; }
    public TuitionClaim Claim { get; private set; } = new();
    public IReadOnlyList<ClaimEvent> SortedHistory { get; private set; } = [];
    public AllowanceSummaryView? AllowanceView { get; private set; }

    public async Task<IActionResult> OnGetAsync(string id)
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        if (Employee is null)
        {
            return Page();
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var claim = await claims.GetClaimAsync(id);
        if (claim is null || !claim.IsFiledBy(Employee.EmployeeId))
        {
            return NotFound();
        }

        Claim = claim;
        SortedHistory = claim.History.OrderByDescending(entry => entry.At).ToList();
        AllowanceView = new AllowanceSummaryView(
            await portalService.GetAllowanceSummaryForClaimAsync(claim),
            Compact: true);
        return Page();
    }

    public static string DocumentKindLabel(string kind) => kind switch
    {
        ClaimDocument.ProofOfPayment => "Proof of payment",
        ClaimDocument.CompletionRecord => "Completion record",
        _ => kind
    };
}
