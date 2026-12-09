using System.Text.RegularExpressions;
using CIDM4390Final.Models;

namespace CIDM4390Final.Services;

/// <summary>
/// Queries employee-scoped tuition reimbursement claims with filtering, sorting, and allowance summaries.
/// </summary>
public sealed partial class EmployeePortalService
{
    private readonly TuitionClaimStore _claimStore;
    private readonly TimeProvider _clock;

    public EmployeePortalService(TuitionClaimStore claimStore, TimeProvider? clock = null)
    {
        _claimStore = claimStore;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<PortalResult> GetEmployeePortalAsync(
        string employeeId,
        string? employeeName,
        PortalQuery query)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
        {
            throw new ArgumentException("An authenticated EmployeeId is required.", nameof(employeeId));
        }

        var normalizedEmployeeId = employeeId.Trim();
        var allClaims = await _claimStore.GetClaimsAsync();

        var employeeClaims = allClaims
            .Where(claim => string.Equals(claim.EmployeeId, normalizedEmployeeId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var resolvedName = !string.IsNullOrWhiteSpace(employeeName)
            ? employeeName.Trim()
            : employeeClaims.Select(c => c.EmployeeName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
              ?? normalizedEmployeeId;

        var allRecords = employeeClaims.Select(MapClaim).ToList();

        var totalPaid = allRecords
            .Where(record => record.Status == PortalStatus.Paid)
            .Sum(record => record.Amount);

        var totalPendingAndApproved = allRecords
            .Where(record => record.Status is PortalStatus.Pending or PortalStatus.Approved or PortalStatus.ActionNeeded)
            .Sum(record => record.Amount);

        IEnumerable<PortalRecord> filtered = allRecords;

        if (query.StartDate.HasValue)
        {
            filtered = filtered.Where(record => record.Date >= query.StartDate.Value);
        }

        if (query.EndDate.HasValue)
        {
            filtered = filtered.Where(record => record.Date <= query.EndDate.Value);
        }

        if (query.Status.HasValue)
        {
            filtered = filtered.Where(record => record.Status == query.Status.Value);
        }

        var sortedRecords = ApplySort(filtered, query.SortBy, query.SortDir).ToList();

        var summary = new PortalSummary(
            totalPaid,
            totalPendingAndApproved,
            allRecords.Count,
            sortedRecords.Count);

        var allowance = BuildAllowanceSummary(employeeClaims, query.AllowanceTerm);

        return new PortalResult(normalizedEmployeeId, resolvedName, sortedRecords, summary, allowance);
    }

    public async Task<AllowanceSummary> GetAllowanceSummaryAsync(string employeeId, string? selectedTermKey = null)
    {
        if (string.IsNullOrWhiteSpace(employeeId))
        {
            throw new ArgumentException("An authenticated EmployeeId is required.", nameof(employeeId));
        }

        var employeeClaims = (await _claimStore.GetClaimsAsync())
            .Where(claim => claim.IsFiledBy(employeeId.Trim()))
            .ToList();

        return BuildAllowanceSummary(employeeClaims, selectedTermKey);
    }

    public async Task<AllowanceSummary> GetAllowanceSummaryForClaimAsync(TuitionClaim claim)
    {
        var employeeClaims = (await _claimStore.GetClaimsAsync())
            .Where(item => item.IsFiledBy(claim.EmployeeId))
            .ToList();

        if (string.IsNullOrWhiteSpace(claim.AcademicTerm))
        {
            return BuildAllowanceSummary(employeeClaims, selectedTermKey: null);
        }

        var now = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        var availableTerms = CollectTermOptions(employeeClaims, now.Year);
        var termLabel = claim.AcademicTerm.Trim();
        var benefitYear = ResolveBenefitYear(claim, now.Year);
        var key = BuildTermKey(termLabel, claim.TermStart, claim.TermEnd);
        var matchingKey = availableTerms.Any(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase))
            ? key
            : null;

        return CalculateAllowanceSummary(
            employeeClaims,
            termLabel,
            claim.TermStart,
            claim.TermEnd,
            benefitYear,
            availableTerms,
            matchingKey);
    }

    public static string FormatStatusLabel(PortalStatus status) => status switch
    {
        PortalStatus.Paid => "Paid",
        PortalStatus.Pending => "Pending",
        PortalStatus.Approved => "Approved",
        PortalStatus.ActionNeeded => "Action Needed",
        PortalStatus.Draft => "Draft",
        PortalStatus.Denied => "Denied",
        _ => status.ToString()
    };

    private static PortalRecord MapClaim(TuitionClaim claim)
    {
        var (status, detail, dateTime, amount) = claim.Status switch
        {
            ClaimStatus.Paid => (
                PortalStatus.Paid,
                string.IsNullOrWhiteSpace(claim.PaymentReference) ? "Reimbursement paid" : $"Paid ({claim.PaymentReference})",
                claim.PaidAt ?? claim.ApprovedAt ?? claim.SubmittedAt ?? claim.CreatedAt,
                claim.PaidAmount > 0 ? claim.PaidAmount : (claim.ApprovedAmount ?? claim.RequestedAmount)),
            ClaimStatus.ApprovedAwaitingPayment => (
                PortalStatus.Approved,
                string.IsNullOrWhiteSpace(claim.ActionNeeded) ? "Approved, awaiting payment" : claim.ActionNeeded,
                claim.ApprovedAt ?? claim.SubmittedAt ?? claim.CreatedAt,
                claim.ApprovedAmount ?? claim.EligibleAmount),
            ClaimStatus.SubmittedToManager => (
                PortalStatus.Pending,
                "Awaiting manager review",
                claim.SubmittedAt ?? claim.CreatedAt,
                claim.RequestedAmount),
            ClaimStatus.AwaitingBenefits => (
                PortalStatus.Pending,
                "Awaiting HR Benefits review",
                claim.SubmittedAt ?? claim.CreatedAt,
                claim.RequestedAmount),
            ClaimStatus.ReturnedByManager => (
                PortalStatus.ActionNeeded,
                "Returned by manager",
                claim.SubmittedAt ?? claim.CreatedAt,
                claim.RequestedAmount),
            ClaimStatus.ReturnedByBenefits => (
                PortalStatus.ActionNeeded,
                "Returned by HR Benefits",
                claim.SubmittedAt ?? claim.CreatedAt,
                claim.RequestedAmount),
            ClaimStatus.Draft => (
                PortalStatus.Draft,
                "Not yet submitted",
                claim.CreatedAt,
                claim.RequestedAmount),
            ClaimStatus.Denied => (
                PortalStatus.Denied,
                string.IsNullOrWhiteSpace(claim.DecisionReason) ? "Claim denied" : claim.DecisionReason,
                claim.DeniedAt ?? claim.ReviewedAt ?? claim.SubmittedAt ?? claim.CreatedAt,
                claim.RequestedAmount),
            _ => (
                PortalStatus.Pending,
                claim.Status.ToString(),
                claim.CreatedAt,
                claim.RequestedAmount)
        };

        var courseTitles = claim.Courses
            .Select(c => string.IsNullOrWhiteSpace(c.Title) ? c.CourseCode : c.Title)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();

        var title = courseTitles.Count > 0
            ? string.Join(", ", courseTitles)
            : (string.IsNullOrWhiteSpace(claim.School) ? "Tuition Reimbursement Claim" : claim.School);

        var subtitleParts = new[] { claim.School, claim.AcademicTerm }
            .Where(part => !string.IsNullOrWhiteSpace(part));
        var subtitle = string.Join(" • ", subtitleParts);
        if (string.IsNullOrWhiteSpace(subtitle))
        {
            subtitle = "Tuition Reimbursement";
        }

        var decisionReason = claim.Status switch
        {
            ClaimStatus.ReturnedByManager or ClaimStatus.ReturnedByBenefits => claim.ReturnReason,
            _ => claim.DecisionReason
        };

        return new PortalRecord(
            Id: claim.Id,
            Reference: claim.Reference,
            Title: title,
            Subtitle: subtitle,
            Date: DateOnly.FromDateTime(dateTime),
            Amount: amount,
            Status: status,
            StatusDetail: detail,
            DecisionReason: decisionReason,
            ReviewedBy: claim.ReviewedBy,
            ReviewedAt: claim.ReviewedAt ?? claim.ApprovedAt ?? claim.DeniedAt,
            History: claim.History.OrderByDescending(e => e.At).ToList());
    }

    private static IEnumerable<PortalRecord> ApplySort(
        IEnumerable<PortalRecord> records,
        string sortBy,
        string sortDir)
    {
        var descending = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);

        return sortBy?.ToLowerInvariant() switch
        {
            "amount" => descending
                ? records.OrderByDescending(r => r.Amount).ThenByDescending(r => r.Date)
                : records.OrderBy(r => r.Amount).ThenBy(r => r.Date),
            "status" => descending
                ? records.OrderByDescending(r => FormatStatusLabel(r.Status)).ThenByDescending(r => r.Date)
                : records.OrderBy(r => FormatStatusLabel(r.Status)).ThenByDescending(r => r.Date),
            _ => descending
                ? records.OrderByDescending(r => r.Date).ThenByDescending(r => r.Reference)
                : records.OrderBy(r => r.Date).ThenBy(r => r.Reference)
        };
    }

    private AllowanceSummary BuildAllowanceSummary(
        IReadOnlyList<TuitionClaim> employeeClaims,
        string? selectedTermKey)
    {
        var now = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        var availableTerms = CollectTermOptions(employeeClaims, now.Year);

        var selected = !string.IsNullOrWhiteSpace(selectedTermKey)
            ? availableTerms.FirstOrDefault(term => string.Equals(term.Key, selectedTermKey.Trim(), StringComparison.OrdinalIgnoreCase))
            : null;
        selected ??= availableTerms.FirstOrDefault();

        if (selected is not null)
        {
            return CalculateAllowanceSummary(
                employeeClaims,
                selected.TermLabel,
                selected.TermStart,
                selected.TermEnd,
                selected.BenefitYear,
                availableTerms,
                selected.Key);
        }

        var datedClaim = employeeClaims
            .Where(c => c.TermEnd.HasValue || c.TermStart.HasValue)
            .OrderByDescending(c => c.TermEnd ?? c.TermStart ?? DateOnly.MinValue)
            .FirstOrDefault();

        var fallbackDate = datedClaim?.TermEnd ?? datedClaim?.TermStart ?? now;
        return CalculateAllowanceSummary(
            employeeClaims,
            DefaultTermLabel(fallbackDate),
            termStart: null,
            termEnd: null,
            fallbackDate.Year,
            availableTerms,
            selectedTermKey: null);
    }

    private static AllowanceSummary CalculateAllowanceSummary(
        IReadOnlyList<TuitionClaim> employeeClaims,
        string termLabel,
        DateOnly? termStart,
        DateOnly? termEnd,
        int benefitYear,
        IReadOnlyList<AllowanceTermOption> availableTerms,
        string? selectedTermKey)
    {
        var termClaims = employeeClaims
            .Where(c =>
                !string.IsNullOrWhiteSpace(c.AcademicTerm) &&
                string.Equals(c.AcademicTerm.Trim(), termLabel, StringComparison.OrdinalIgnoreCase) &&
                c.TermStart == termStart &&
                c.TermEnd == termEnd)
            .ToList();

        var annualClaims = employeeClaims
            .Where(c => ResolveBenefitYear(c, benefitYear) == benefitYear)
            .ToList();

        var termApprovedPending = termClaims
            .Where(c => c.Status == ClaimStatus.ApprovedAwaitingPayment)
            .Sum(TuitionClaimStore.AllowanceConsumedAmount);
        var termPaid = termClaims
            .Where(c => c.Status == ClaimStatus.Paid)
            .Sum(TuitionClaimStore.AllowanceConsumedAmount);
        var termUsed = termApprovedPending + termPaid;
        var termRemaining = Math.Max(0m, TuitionClaimStore.TermLimit - termUsed);
        var termPendingReview = termClaims
            .Where(c => c.IsAwaitingReview)
            .Sum(c => c.RequestedAmount);

        var annualApprovedPending = annualClaims
            .Where(c => c.Status == ClaimStatus.ApprovedAwaitingPayment)
            .Sum(TuitionClaimStore.AllowanceConsumedAmount);
        var annualPaid = annualClaims
            .Where(c => c.Status == ClaimStatus.Paid)
            .Sum(TuitionClaimStore.AllowanceConsumedAmount);
        var annualUsed = annualApprovedPending + annualPaid;
        var annualRemaining = Math.Max(0m, TuitionClaimStore.AnnualLimit - annualUsed);
        var annualPendingReview = annualClaims
            .Where(c => c.IsAwaitingReview)
            .Sum(c => c.RequestedAmount);

        return new AllowanceSummary(
            TermLabel: termLabel,
            BenefitYear: benefitYear,
            TermLimit: TuitionClaimStore.TermLimit,
            TermUsed: termUsed,
            TermRemaining: termRemaining,
            AnnualLimit: TuitionClaimStore.AnnualLimit,
            AnnualUsed: annualUsed,
            AnnualRemaining: annualRemaining,
            TermApprovedPendingPayment: termApprovedPending,
            TermPaid: termPaid,
            TermPendingReview: termPendingReview,
            AnnualApprovedPendingPayment: annualApprovedPending,
            AnnualPaid: annualPaid,
            AnnualPendingReview: annualPendingReview,
            AvailableTerms: availableTerms,
            SelectedTermKey: selectedTermKey);
    }

    private static IReadOnlyList<AllowanceTermOption> CollectTermOptions(
        IReadOnlyList<TuitionClaim> employeeClaims,
        int fallbackYear) =>
        employeeClaims
            .Where(c => !string.IsNullOrWhiteSpace(c.AcademicTerm))
            .GroupBy(c => (
                TermUpper: c.AcademicTerm.Trim().ToUpperInvariant(),
                c.TermStart,
                c.TermEnd))
            .Select(group =>
            {
                var rep = group
                    .OrderByDescending(c => c.TermEnd ?? c.TermStart ?? DateOnly.MinValue)
                    .ThenByDescending(c => c.LastActivityAt)
                    .First();
                var termLabel = rep.AcademicTerm.Trim();
                var benefitYear = ResolveBenefitYear(rep, fallbackYear);
                return (
                    Option: new AllowanceTermOption(
                        BuildTermKey(termLabel, rep.TermStart, rep.TermEnd),
                        termLabel,
                        benefitYear,
                        rep.TermStart,
                        rep.TermEnd),
                    SortDate: rep.TermEnd ?? rep.TermStart ?? DateOnly.MinValue,
                    LastActivity: group.Max(c => c.LastActivityAt));
            })
            .OrderByDescending(entry => entry.SortDate)
            .ThenByDescending(entry => entry.LastActivity)
            .ThenBy(entry => entry.Option.TermLabel, StringComparer.OrdinalIgnoreCase)
            .Select(entry => entry.Option)
            .ToList();

    private static string BuildTermKey(string termLabel, DateOnly? termStart, DateOnly? termEnd) =>
        $"{termLabel.Trim()}|{termStart?.ToString("yyyy-MM-dd") ?? ""}|{termEnd?.ToString("yyyy-MM-dd") ?? ""}";

    private static int ResolveBenefitYear(TuitionClaim claim, int fallbackYear)
    {
        if (claim.TermEnd is { } termEnd)
        {
            return termEnd.Year;
        }

        if (claim.TermStart is { } termStart)
        {
            return termStart.Year;
        }

        var match = YearRegex().Match(claim.AcademicTerm);
        if (match.Success && int.TryParse(match.Value, out var parsedYear))
        {
            return parsedYear;
        }

        var activityDate = claim.PaidAt ?? claim.ApprovedAt ?? claim.SubmittedAt ?? claim.CreatedAt;
        return activityDate != default ? activityDate.Year : fallbackYear;
    }

    private static string DefaultTermLabel(DateOnly date) => date.Month switch
    {
        <= 5 => $"Spring {date.Year}",
        <= 8 => $"Summer {date.Year}",
        _ => $"Fall {date.Year}"
    };

    [GeneratedRegex(@"\b(?:19|20)\d{2}\b")]
    private static partial Regex YearRegex();
}
