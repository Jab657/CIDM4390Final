using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.AdminPortal;

public class IndexModel(TuitionClaimStore claimStore) : PageModel
{
    public IReadOnlyList<TuitionClaim> Claims { get; private set; } = [];
    public decimal TotalPaid { get; private set; }
    public decimal TotalPendingAndApproved { get; private set; }

    public async Task OnGetAsync()
    {
        var allClaims = await claimStore.GetClaimsAsync();
        Claims = allClaims
            .OrderByDescending(c => c.PaidAt ?? c.ApprovedAt ?? c.SubmittedAt ?? c.CreatedAt)
            .ThenByDescending(c => c.Reference)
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

    public static string FormatClaimStatus(ClaimStatus status) => status switch
    {
        ClaimStatus.Draft => "Draft",
        ClaimStatus.SubmittedToManager => "Manager Review",
        ClaimStatus.ReturnedByManager => "Returned (Manager)",
        ClaimStatus.AwaitingBenefits => "Benefits Review",
        ClaimStatus.ReturnedByBenefits => "Returned (Benefits)",
        ClaimStatus.ApprovedAwaitingPayment => "Approved",
        ClaimStatus.Paid => "Paid",
        ClaimStatus.Denied => "Denied",
        _ => status.ToString()
    };
}
