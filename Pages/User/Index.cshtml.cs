using CIDM4390Final.Auth;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.UserPortal;

public class IndexModel : PageModel
{
    private readonly EmployeePortalService _portalService;

    public IndexModel(EmployeePortalService portalService)
    {
        _portalService = portalService;
    }

    [BindProperty(SupportsGet = true)]
    public DateOnly? StartDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? EndDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public PortalStatus? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public string SortBy { get; set; } = "Date";

    [BindProperty(SupportsGet = true)]
    public string SortDir { get; set; } = "desc";

    public PortalResult Portal { get; private set; } = new(
        "",
        "",
        [],
        new PortalSummary(0m, 0m, 0, 0));

    public bool HasActiveFilters =>
        StartDate.HasValue || EndDate.HasValue || Status.HasValue;

    public bool HasInvalidDateRange =>
        StartDate.HasValue && EndDate.HasValue && StartDate.Value > EndDate.Value;

    public async Task<IActionResult> OnGetAsync()
    {
        var employeeId = SignedInUser.EmployeeIdOf(User);
        if (string.IsNullOrWhiteSpace(employeeId))
        {
            return Redirect("/Account/Login");
        }

        SortBy = NormalizeSortBy(SortBy);
        SortDir = string.Equals(SortDir, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";

        var employeeName = SignedInUser.EmployeeNameOf(User);
        var query = new PortalQuery(StartDate, EndDate, Status, SortBy, SortDir);
        Portal = await _portalService.GetEmployeePortalAsync(employeeId, employeeName, query);

        return Page();
    }

    public string GetNextSortDir(string column)
    {
        if (string.Equals(SortBy, column, StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        }

        return column == "Status" ? "asc" : "desc";
    }

    public string GetSortIndicator(string column)
    {
        if (!string.Equals(SortBy, column, StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        return string.Equals(SortDir, "asc", StringComparison.OrdinalIgnoreCase) ? " ↑" : " ↓";
    }

    public static string GetStatusBadgeClass(PortalStatus status) => status switch
    {
        PortalStatus.Paid => "portal-badge portal-badge-paid",
        PortalStatus.Approved => "portal-badge portal-badge-approved",
        PortalStatus.Pending => "portal-badge portal-badge-pending",
        PortalStatus.ActionNeeded => "portal-badge portal-badge-action",
        PortalStatus.Draft => "portal-badge portal-badge-draft",
        PortalStatus.Denied => "portal-badge portal-badge-denied",
        _ => "portal-badge portal-badge-draft"
    };

    private static string NormalizeSortBy(string? sortBy) => sortBy?.ToLowerInvariant() switch
    {
        "amount" => "Amount",
        "status" => "Status",
        _ => "Date"
    };
}
