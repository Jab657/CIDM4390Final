using System.Text.Json.Serialization;

namespace CIDM4390Final.Models;

public enum ClaimStatus
{
    Draft,
    SubmittedToManager,
    ReturnedByManager,
    AwaitingBenefits,
    ReturnedByBenefits,
    ApprovedAwaitingPayment,
    Paid,
    Denied
}

public sealed class TuitionClaim
{
    /// <summary>The most courses one Claim can list.</summary>
    public const int MaxCourses = 4;

    /// <summary>Why a Claim with more than <see cref="MaxCourses"/> courses is refused.</summary>
    public const string TooManyCoursesMessage = "A claim can list at most four courses.";

    /// <summary>The most documents of one type (Proof of payment or Completion record) one Claim can hold.</summary>
    public const int MaxDocumentsPerKind = 5;

    /// <summary>A document must be smaller than this many bytes (10 MB).</summary>
    public const long MaxDocumentBytes = 10 * 1024 * 1024;

    /// <summary>Why a document of <see cref="MaxDocumentBytes"/> or more is refused.</summary>
    public const string DocumentTooLargeMessage = "Each document must be smaller than 10 MB.";

    /// <summary>Why a document beyond <see cref="MaxDocumentsPerKind"/> of one type is refused.</summary>
    public const string TooManyDocumentsMessage = "A claim can have at most five documents of each type.";

    /// <summary>The documents of this type (<see cref="ClaimDocument.ProofOfPayment"/> or <see cref="ClaimDocument.CompletionRecord"/>).</summary>
    public IEnumerable<ClaimDocument> DocumentsOf(string kind) => Documents.Where(document => document.Kind == kind);

    /// <summary>Whether this Claim is filed under the Employee with this ID. Employee IDs match ignoring case.</summary>
    public bool IsFiledBy(string employeeId) =>
        string.Equals(EmployeeId, employeeId, StringComparison.OrdinalIgnoreCase);

    public string Id { get; set; } = "";
    public string Reference { get; set; } = "";
    public string EmployeeId { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public string Department { get; set; } = "";
    public string ManagerName { get; set; } = "";
    /// <summary>The Employee's hire date when the Claim was started, or <c>null</c> when their profile did not record it.</summary>
    public DateOnly? HireDate { get; set; }
    public bool EmployeeIsActive { get; set; } = true;
    public bool EmployeeIsFullTime { get; set; } = true;
    public string School { get; set; } = "";
    public string AcademicTerm { get; set; } = "";
    public DateOnly? TermStart { get; set; }
    public DateOnly? TermEnd { get; set; }
    public string WorkPurpose { get; set; } = "";
    public ClaimStatus Status { get; set; }
    public List<CourseCharge> Courses { get; set; } = [];
    public List<ClaimDocument> Documents { get; set; } = [];
    public List<ClaimEvent> History { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? DeniedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentReference { get; set; }
    public string? PaymentIssue { get; set; }
    public string? ReturnReason { get; set; }
    public string? DecisionReason { get; set; }
    public string? ActionNeeded { get; set; }
    public bool PaymentEvidenceVerified { get; set; }
    public bool CompletionEvidenceVerified { get; set; }
    public bool WasSubmittedTimely { get; set; }
    public bool RequiresManagerReview { get; set; }

    [JsonIgnore]
    public decimal RequestedAmount => Courses.Sum(course => course.RequestedAmount);

    [JsonIgnore]
    public decimal EligibleAmount => Courses
        .Where(course => course.HasQualifyingGrade)
        .Sum(course => course.EligibleAmount);

    [JsonIgnore]
    public bool IsAwaitingReview =>
        Status is ClaimStatus.SubmittedToManager or ClaimStatus.AwaitingBenefits;

    [JsonIgnore]
    public bool IsReturned =>
        Status is ClaimStatus.ReturnedByManager or ClaimStatus.ReturnedByBenefits;

    [JsonIgnore]
    public bool IsEditableByEmployee =>
        Status is ClaimStatus.Draft or ClaimStatus.ReturnedByManager or ClaimStatus.ReturnedByBenefits;

    [JsonIgnore]
    public DateTime LastActivityAt =>
        History.Count > 0
            ? History.Max(entry => entry.At)
            : (PaidAt ?? ApprovedAt ?? DeniedAt ?? SubmittedAt ?? CreatedAt);
}

public sealed class CourseCharge
{
    /// <summary>Standard grades accepted on a course row, in display order.</summary>
    public static readonly IReadOnlyList<string> ValidGrades =
        ["A", "A-", "B+", "B", "B-", "C+", "C", "C-", "D+", "D", "D-", "F", "Pass", "Fail"];

    private static readonly HashSet<string> QualifyingGrades =
        new(["A", "A-", "B+", "B", "B-", "C+", "C", "Pass"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether <paramref name="grade"/> is one of <see cref="ValidGrades"/> (ignoring case and surrounding whitespace).</summary>
    public static bool IsValidGrade(string? grade) =>
        !string.IsNullOrWhiteSpace(grade) &&
        ValidGrades.Contains(grade.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Canonical casing for <paramref name="grade"/> when valid, or trimmed text otherwise.</summary>
    public static string NormalizeGrade(string? grade)
    {
        if (string.IsNullOrWhiteSpace(grade))
        {
            return "";
        }

        var trimmed = grade.Trim();
        return ValidGrades.FirstOrDefault(valid => string.Equals(valid, trimmed, StringComparison.OrdinalIgnoreCase)) ?? trimmed;
    }

    public string CourseCode { get; set; } = "";
    public string Title { get; set; } = "";
    public decimal TuitionPaid { get; set; }
    public decimal MandatoryFeesPaid { get; set; }
    public decimal ExcludedCosts { get; set; }
    public decimal ScholarshipsAndDiscounts { get; set; }
    public decimal? VerifiedEligibleAmount { get; set; }
    public string Grade { get; set; } = "";

    [JsonIgnore]
    public decimal RequestedAmount =>
        Math.Max(0, TuitionPaid + MandatoryFeesPaid + ExcludedCosts - ScholarshipsAndDiscounts);

    [JsonIgnore]
    public decimal CalculatedEligibleAmount =>
        Math.Max(0, TuitionPaid + MandatoryFeesPaid - ScholarshipsAndDiscounts);

    [JsonIgnore]
    public bool HasQualifyingGrade => QualifyingGrades.Contains(Grade.Trim());

    [JsonIgnore]
    public decimal EligibleAmount =>
        !HasQualifyingGrade
            ? 0
            : Math.Clamp(VerifiedEligibleAmount ?? CalculatedEligibleAmount, 0, CalculatedEligibleAmount);
}

public sealed class ClaimDocument
{
    /// <summary>The <see cref="Kind"/> of a Proof of payment.</summary>
    public const string ProofOfPayment = "Payment";

    /// <summary>The <see cref="Kind"/> of a Completion record.</summary>
    public const string CompletionRecord = "Completion";

    public string Id { get; set; } = "";
    public string Kind { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? StorageName { get; set; }
    public string? Note { get; set; }
    public bool IsSample { get; set; }
}

public sealed class ClaimEvent
{
    public DateTime At { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public ClaimStatus? FromStatus { get; set; }
    public ClaimStatus? ToStatus { get; set; }
    public string? Reason { get; set; }
}

public sealed record ApprovalEstimate(
    decimal EligibleAmount,
    decimal TermUsed,
    decimal AnnualUsed,
    decimal TermAvailable,
    decimal AnnualAvailable,
    decimal PotentialApproval);

public static class ClaimStatusExtensions
{
    public static string ToDisplayLabel(this ClaimStatus status) => status switch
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

    public static string ToBadgeClass(this ClaimStatus status) => status switch
    {
        ClaimStatus.Paid => "portal-badge portal-badge-paid",
        ClaimStatus.ApprovedAwaitingPayment => "portal-badge portal-badge-approved",
        ClaimStatus.SubmittedToManager or ClaimStatus.AwaitingBenefits => "portal-badge portal-badge-pending",
        ClaimStatus.ReturnedByManager or ClaimStatus.ReturnedByBenefits => "portal-badge portal-badge-action",
        ClaimStatus.Draft => "portal-badge portal-badge-draft",
        ClaimStatus.Denied => "portal-badge portal-badge-denied",
        _ => "portal-badge portal-badge-draft"
    };
}
