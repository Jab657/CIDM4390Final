using CIDM4390Final.Models;

namespace CIDM4390Final.Services;

/// <summary>
/// Queries employee-scoped tuition reimbursement claims with filtering and sorting.
/// </summary>
public sealed class EmployeePortalService
{
    private readonly TuitionClaimStore _claimStore;

    public EmployeePortalService(TuitionClaimStore claimStore)
    {
        _claimStore = claimStore;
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

        return new PortalResult(normalizedEmployeeId, resolvedName, sortedRecords, summary);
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
}
