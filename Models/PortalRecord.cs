namespace CIDM4390Final.Models;

public enum PortalStatus
{
    Paid,
    Pending,
    Approved,
    ActionNeeded,
    Draft,
    Denied
}

public sealed record PortalRecord(
    string Id,
    string Reference,
    string Title,
    string Subtitle,
    DateOnly Date,
    decimal Amount,
    PortalStatus Status,
    string StatusDetail,
    string? DecisionReason = null,
    string? ReviewedBy = null,
    DateTime? ReviewedAt = null,
    IReadOnlyList<ClaimEvent>? History = null);

public sealed record PortalQuery(
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    PortalStatus? Status = null,
    string SortBy = "Date",
    string SortDir = "desc",
    string? AllowanceTerm = null);

public sealed record PortalSummary(
    decimal TotalPaid,
    decimal TotalPendingAndApproved,
    int TotalRecordCount,
    int FilteredRecordCount);

public sealed record AllowanceTermOption(
    string Key,
    string TermLabel,
    int BenefitYear,
    DateOnly? TermStart,
    DateOnly? TermEnd);

public sealed record AllowanceSummary(
    string TermLabel,
    int BenefitYear,
    decimal TermLimit,
    decimal TermUsed,
    decimal TermRemaining,
    decimal AnnualLimit,
    decimal AnnualUsed,
    decimal AnnualRemaining,
    decimal TermApprovedPendingPayment,
    decimal TermPaid,
    decimal TermPendingReview,
    decimal AnnualApprovedPendingPayment,
    decimal AnnualPaid,
    decimal AnnualPendingReview,
    IReadOnlyList<AllowanceTermOption> AvailableTerms,
    string? SelectedTermKey = null)
{
    public decimal EffectiveRemaining => Math.Min(TermRemaining, AnnualRemaining);
}

public sealed record PortalResult(
    string EmployeeId,
    string EmployeeName,
    IReadOnlyList<PortalRecord> Records,
    PortalSummary Summary,
    AllowanceSummary? Allowance = null);
