using CIDM4390Final.Auth;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.AdminPortal;

[Authorize(Policy = Policies.Admin)]
public class ReviewModel(TuitionClaimStore claimStore) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Id { get; set; } = "";

    [BindProperty]
    public string Action { get; set; } = "";

    [BindProperty]
    public bool PaymentEvidenceVerified { get; set; }

    [BindProperty]
    public bool CompletionEvidenceVerified { get; set; }

    [BindProperty]
    public decimal[] VerifiedCosts { get; set; } = [];

    [BindProperty]
    public string? Reason { get; set; }

    public TuitionClaim Claim { get; private set; } = new();
    public ApprovalEstimate Estimate { get; private set; } = new(0m, 0m, 0m, 0m, 0m, 0m);
    public int? BenefitYear { get; private set; }
    public IReadOnlyList<TuitionClaim> PriorClaims { get; private set; } = [];
    public IReadOnlyList<ClaimEvent> SortedHistory { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadClaimAsync(populateFormInputs: true))
        {
            return NotFound();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var existing = await claimStore.GetClaimAsync(Id);
        if (existing is null)
        {
            return NotFound();
        }

        var actor = SignedInUser.EmployeeNameOf(User) ?? User.Identity?.Name ?? "Admin";

        try
        {
            var normalizedCosts = VerifiedCosts.Length == existing.Courses.Count ? VerifiedCosts : null;
            var updated = await claimStore.ReviewByAdminAsync(
                Id,
                Action,
                PaymentEvidenceVerified,
                CompletionEvidenceVerified,
                normalizedCosts,
                Reason,
                actor);

            StatusMessage = updated.Status switch
            {
                ClaimStatus.ApprovedAwaitingPayment =>
                    $"Claim {updated.Reference} approved for {(updated.ApprovedAmount ?? 0m):C}.",
                ClaimStatus.Denied =>
                    $"Claim {updated.Reference} denied.",
                ClaimStatus.ReturnedByManager or ClaimStatus.ReturnedByBenefits =>
                    $"Claim {updated.Reference} returned to employee for correction.",
                _ => $"Claim {updated.Reference} updated."
            };

            return RedirectToPage("/Admin/Review", new { id = Id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadClaimAsync(populateFormInputs: false);
            return Page();
        }
    }

    public async Task<IActionResult> OnGetDocumentAsync(string documentId)
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(documentId))
        {
            return NotFound();
        }

        try
        {
            var document = await claimStore.GetDocumentAsync(Id, documentId);
            if (document is null || !System.IO.File.Exists(document.Value.Path))
            {
                return NotFound();
            }

            var contentType = Path.GetExtension(document.Value.FileName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };

            return PhysicalFile(document.Value.Path, contentType, document.Value.FileName);
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    private async Task<bool> LoadClaimAsync(bool populateFormInputs)
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            return false;
        }

        var claim = await claimStore.GetClaimAsync(Id);
        if (claim is null)
        {
            return false;
        }

        Claim = claim;
        BenefitYear = TuitionClaimStore.GetBenefitYear(claim);
        Estimate = await claimStore.GetApprovalEstimateAsync(Id);
        PriorClaims = await claimStore.GetPriorClaimsForReviewAsync(Id);
        SortedHistory = claim.History.OrderByDescending(entry => entry.At).ToList();

        if (populateFormInputs)
        {
            PaymentEvidenceVerified = claim.PaymentEvidenceVerified;
            CompletionEvidenceVerified = claim.CompletionEvidenceVerified;
            VerifiedCosts = claim.Courses
                .Select(course => course.VerifiedEligibleAmount ?? (course.HasQualifyingGrade ? course.CalculatedEligibleAmount : 0m))
                .ToArray();
        }

        return true;
    }
}
