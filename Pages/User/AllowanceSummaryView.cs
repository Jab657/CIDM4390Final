using CIDM4390Final.Models;

namespace CIDM4390Final.Pages.UserPortal;

public sealed record AllowanceSummaryView(
    AllowanceSummary Summary,
    bool ShowTermSwitcher = false,
    bool Compact = false,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    PortalStatus? Status = null,
    string? SortBy = null,
    string? SortDir = null);
