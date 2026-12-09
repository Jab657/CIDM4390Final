using CIDM4390Final.Auth;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.AdminPortal;

[Authorize(Policy = Policies.Admin)]
public class IndexModel(TuitionClaimStore claimStore) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public ClaimStatus? StatusFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    public IReadOnlyList<TuitionClaim> Claims { get; private set; } = [];
    public IReadOnlyList<TuitionClaim> PendingReviewClaims { get; private set; } = [];
    public IReadOnlyList<TuitionClaim> FilteredClaims { get; private set; } = [];
    public IReadOnlyList<AdminHistoryEntry> ActivityLog { get; private set; } = [];
    public decimal TotalPaid { get; private set; }
    public decimal TotalPendingAndApproved { get; private set; }

    public bool HasActiveHistoryFilters =>
        StatusFilter.HasValue || !string.IsNullOrWhiteSpace(Search);

    public async Task OnGetAsync()
    {
        var allClaims = await claimStore.GetClaimsAsync();

        Claims = allClaims
            .OrderByDescending(c => c.LastActivityAt)
            .ThenByDescending(c => c.Reference)
            .ToList();

        PendingReviewClaims = Claims
            .Where(c => c.IsAwaitingReview)
            .OrderBy(c => c.SubmittedAt ?? c.CreatedAt)
            .ThenBy(c => c.Reference)
            .ToList();

        FilteredClaims = ApplyHistoryFilters(Claims).ToList();

        ActivityLog = FilteredClaims
            .SelectMany(claim => claim.History.Select(evt => new AdminHistoryEntry(
                claim.Id,
                claim.Reference,
                claim.EmployeeName,
                claim.EmployeeId,
                evt.At,
                evt.Actor,
                evt.Action,
                evt.FromStatus,
                evt.ToStatus,
                evt.Reason)))
            .OrderByDescending(entry => entry.At)
            .ThenByDescending(entry => entry.Reference)
            .ToList();

        TotalPaid = Claims
            .Where(c => c.Status == ClaimStatus.Paid)
            .Sum(c => c.PaidAmount > 0 ? c.PaidAmount : (c.ApprovedAmount ?? c.RequestedAmount));

        TotalPendingAndApproved = Claims
            .Where(c => c.Status is ClaimStatus.SubmittedToManager
                or ClaimStatus.AwaitingBenefits
                or ClaimStatus.ReturnedByManager
                or ClaimStatus.ReturnedByBenefits
                or ClaimStatus.ApprovedAwaitingPayment)
            .Sum(c => c.ApprovedAmount ?? c.RequestedAmount);
    }

    public static string FormatClaimStatus(ClaimStatus status) => status.ToDisplayLabel();

    private IEnumerable<TuitionClaim> ApplyHistoryFilters(IEnumerable<TuitionClaim> claims)
    {
        if (StatusFilter.HasValue)
        {
            claims = claims.Where(c => c.Status == StatusFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            claims = claims.Where(c =>
                c.Reference.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.EmployeeName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.EmployeeId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.School.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.AcademicTerm.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        return claims;
    }

    public sealed record AdminHistoryEntry(
        string ClaimId,
        string Reference,
        string EmployeeName,
        string EmployeeId,
        DateTime At,
        string Actor,
        string Action,
        ClaimStatus? FromStatus,
        ClaimStatus? ToStatus,
        string? Reason);
}
