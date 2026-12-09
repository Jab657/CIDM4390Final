using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.UserPortal;

public class IndexModel : PageModel
{
    private readonly EmployeePortalService _portalService;
    private readonly EmployeeDirectory _employees;

    public IndexModel(EmployeePortalService portalService, EmployeeDirectory employees)
    {
        _portalService = portalService;
        _employees = employees;
    }

    /// <summary>The signed-in Employee, or <c>null</c> when the Standard User has no employee record.</summary>
    public Employee? Employee { get; private set; }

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

    [BindProperty(SupportsGet = true)]
    public string? AllowanceTerm { get; set; }

    public PortalResult Portal { get; private set; } = new(
        "",
        "",
        [],
        new PortalSummary(0m, 0m, 0, 0));

    public AllowanceSummaryView? AllowanceView => Portal.Allowance is { } allowance
        ? new AllowanceSummaryView(
            allowance,
            ShowTermSwitcher: true,
            Compact: false,
            StartDate: StartDate,
            EndDate: EndDate,
            Status: Status,
            SortBy: SortBy,
            SortDir: SortDir)
        : null;

    public bool HasActiveFilters =>
        StartDate.HasValue || EndDate.HasValue || Status.HasValue;

    public bool HasInvalidDateRange =>
        StartDate.HasValue && EndDate.HasValue && StartDate.Value > EndDate.Value;

    public async Task<IActionResult> OnGetAsync()
    {
        Employee = await _employees.SignedInEmployeeAsync(User);
        if (Employee is null)
        {
            // No employee record: the page explains why there are no Claims, rather than sending them to sign in again.
            return Page();
        }

        SortBy = NormalizeSortBy(SortBy);
        SortDir = string.Equals(SortDir, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";

        var query = new PortalQuery(StartDate, EndDate, Status, SortBy, SortDir, AllowanceTerm);
        Portal = await _portalService.GetEmployeePortalAsync(Employee.EmployeeId, Employee.Name, query);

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
