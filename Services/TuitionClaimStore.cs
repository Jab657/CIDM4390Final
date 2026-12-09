using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CIDM4390Final.Models;

namespace CIDM4390Final.Services;

public sealed partial class TuitionClaimStore
{
    public const decimal TermLimit = 4000m;
    public const decimal AnnualLimit = 8000m;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png"
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _dataPath;
    private readonly string _documentPath;
    private readonly TimeProvider _clock;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    private List<TuitionClaim> _claims = [];

    /// <summary>Configuration key for the folder holding the claims file and stored documents.</summary>
    public const string DataFolderSetting = "ClaimStore:DataFolder";
    public const string DataDirectorySetting = "TuitionClaims:DataDirectory";

    public TuitionClaimStore(
        IWebHostEnvironment environment,
        IConfiguration? configuration = null,
        TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        var configuredDirectory = configuration?[DataFolderSetting];
        if (string.IsNullOrWhiteSpace(configuredDirectory))
        {
            configuredDirectory = configuration?[DataDirectorySetting];
        }

        var dataDirectory = string.IsNullOrWhiteSpace(configuredDirectory)
            ? Path.Combine(environment.ContentRootPath, "App_Data")
            : Path.IsPathRooted(configuredDirectory)
                ? configuredDirectory
                : Path.Combine(environment.ContentRootPath, configuredDirectory);

        _dataPath = Path.Combine(dataDirectory, "claims.json");
        _documentPath = Path.Combine(dataDirectory, "documents");
    }

    public async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_dataPath)!);
            Directory.CreateDirectory(_documentPath);

            if (File.Exists(_dataPath))
            {
                var json = await File.ReadAllTextAsync(_dataPath);
                _claims = JsonSerializer.Deserialize<List<TuitionClaim>>(json, _jsonOptions)
                    ?? throw new InvalidDataException("The saved tuition claim data is empty or invalid.");
            }
            else
            {
                _claims = CreateSampleClaims();
                await SaveAsync();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<TuitionClaim>> GetClaimsAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return _claims.Select(Clone).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim?> GetClaimAsync(string id)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = _claims.FirstOrDefault(item => item.Id == id);
            return claim is null ? null : Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim> SaveDraftAsync(TuitionClaim input, string actor)
    {
        if (input.Courses.Count > TuitionClaim.MaxCourses)
        {
            throw new InvalidOperationException(TuitionClaim.TooManyCoursesMessage);
        }

        if (input.Courses.Any(course =>
                course.TuitionPaid < 0 ||
                course.MandatoryFeesPaid < 0 ||
                course.ExcludedCosts < 0 ||
                course.ScholarshipsAndDiscounts < 0))
        {
            throw new InvalidOperationException("Course costs and discounts cannot be negative.");
        }

        if (input.Courses.Any(course =>
                !string.IsNullOrWhiteSpace(course.Grade) &&
                !CourseCharge.IsValidGrade(course.Grade)))
        {
            throw new InvalidOperationException("Enter a valid grade (A through F, Pass, or Fail) for each course.");
        }

        foreach (var course in input.Courses)
        {
            course.Grade = CourseCharge.NormalizeGrade(course.Grade);
        }

        await _gate.WaitAsync();
        try
        {
            var isNew = string.IsNullOrWhiteSpace(input.Id);
            TuitionClaim claim;
            ClaimStatus? previousStatus = null;
            if (isNew)
            {
                claim = input;
                claim.Id = Guid.NewGuid().ToString("N");
                var previousReference = _claims
                    .Select(item => ReferenceNumber(item.Reference))
                    .DefaultIfEmpty(1000)
                    .Max();
                claim.Reference = $"TR-{previousReference + 1}";
                claim.CreatedAt = UtcNow;
                claim.Status = ClaimStatus.Draft;
                claim.History = [];
                claim.Documents = [];
                _claims.Add(claim);
            }
            else
            {
                claim = Find(input.Id);
                previousStatus = claim.Status;
                if (!claim.IsEditableByEmployee)
                {
                    throw new InvalidOperationException("Only a draft or returned claim can be edited.");
                }

                if (claim.Status == ClaimStatus.ReturnedByBenefits && HasSubstantiveChanges(claim, input))
                {
                    claim.RequiresManagerReview = true;
                }

                claim.School = input.School;
                claim.AcademicTerm = input.AcademicTerm;
                claim.TermStart = input.TermStart;
                claim.TermEnd = input.TermEnd;
                claim.WorkPurpose = input.WorkPurpose;
                claim.Courses = input.Courses;
            }

            var eventAction = isNew
                ? "Saved draft"
                : previousStatus == ClaimStatus.Draft
                    ? "Updated draft"
                    : "Updated claim";
            AddEvent(claim, actor, eventAction, fromStatus: previousStatus, toStatus: claim.Status);
            await SaveAsync();
            return Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ClaimDocument> AddEvidenceAsync(
        string claimId,
        string kind,
        string fileName,
        Stream content,
        long length,
        string actor)
    {
        var extension = Path.GetExtension(fileName);
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("Upload a PDF, JPG, or PNG document.");
        }

        if (length <= 0)
        {
            throw new InvalidOperationException("The file is empty.");
        }

        if (length >= TuitionClaim.MaxDocumentBytes)
        {
            throw new InvalidOperationException(TuitionClaim.DocumentTooLargeMessage);
        }

        if (kind is not (ClaimDocument.ProofOfPayment or ClaimDocument.CompletionRecord))
        {
            throw new InvalidOperationException("Choose a valid evidence type.");
        }

        await _gate.WaitAsync();
        try
        {
            var claim = Find(claimId);
            if (!claim.IsEditableByEmployee)
            {
                throw new InvalidOperationException("Evidence can only be added to a draft or returned claim.");
            }

            if (claim.DocumentsOf(kind).Count() >= TuitionClaim.MaxDocumentsPerKind)
            {
                throw new InvalidOperationException(TuitionClaim.TooManyDocumentsMessage);
            }

            var storedName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var path = Path.Combine(_documentPath, storedName);
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await content.CopyToAsync(output);
            }

            var document = new ClaimDocument
            {
                Id = Guid.NewGuid().ToString("N"),
                Kind = kind,
                FileName = Path.GetFileName(fileName),
                StorageName = storedName
            };
            claim.Documents.Add(document);
            AddEvent(claim, actor, $"Added {kind.ToLowerInvariant()} evidence", fromStatus: claim.Status, toStatus: claim.Status);
            await SaveAsync();
            return document;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Removes a document from a Draft or returned Claim and deletes its stored file.
    /// Refuses any Claim that is not a Draft or returned Claim.
    /// </summary>
    public async Task RemoveDocumentAsync(string claimId, string documentId, string actor)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = Find(claimId);
            if (!claim.IsEditableByEmployee)
            {
                throw new InvalidOperationException("Documents can only be removed from a draft or returned claim.");
            }

            var document = claim.Documents.FirstOrDefault(item => item.Id == documentId)
                ?? throw new InvalidOperationException("The requested document could not be found.");
            claim.Documents.Remove(document);
            AddEvent(claim, actor, $"Removed {document.Kind.ToLowerInvariant()} evidence", fromStatus: claim.Status, toStatus: claim.Status);
            await SaveAsync();

            // After the save, so a failed save never leaves the Claim listing a document whose file is gone.
            if (document.StorageName is not null)
            {
                File.Delete(Path.Combine(_documentPath, document.StorageName));
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim> SubmitAsync(string id, string actor)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = Find(id);
            if (!claim.IsEditableByEmployee)
            {
                throw new InvalidOperationException("This claim is not ready to be submitted.");
            }

            // Without a hire date the 90-day rule cannot be checked. Only HR Benefits can fix that, so it is reported
            // before anything the Employee could fix themselves.
            if (claim.HireDate is not { } hireDate)
            {
                throw new InvalidOperationException("Your employee profile is incomplete — contact HR Benefits.");
            }

            if (string.IsNullOrWhiteSpace(claim.School) ||
                string.IsNullOrWhiteSpace(claim.AcademicTerm) ||
                claim.TermStart is null ||
                claim.TermEnd is null ||
                claim.TermStart > claim.TermEnd ||
                claim.Courses.Count == 0 ||
                claim.Courses.Any(course => string.IsNullOrWhiteSpace(course.Title) || !CourseCharge.IsValidGrade(course.Grade)) ||
                string.IsNullOrWhiteSpace(claim.WorkPurpose))
            {
                throw new InvalidOperationException("Complete the school, term dates, at least one course with a valid grade, and work-purpose fields before submitting.");
            }

            var missingDocuments = new[]
                {
                    (Kind: ClaimDocument.ProofOfPayment, Name: "a Proof of payment"),
                    (Kind: ClaimDocument.CompletionRecord, Name: "a Completion record"),
                }
                .Where(type => !claim.DocumentsOf(type.Kind).Any())
                .Select(type => type.Name)
                .ToList();
            if (missingDocuments.Count > 0)
            {
                throw new InvalidOperationException($"Attach {string.Join(" and ", missingDocuments)} before submitting.");
            }

            if (!claim.EmployeeIsActive ||
                !claim.EmployeeIsFullTime ||
                claim.TermStart.Value < hireDate.AddDays(90))
            {
                throw new InvalidOperationException("Only active, full-time employees with at least 90 days of service when the term started can submit a claim.");
            }

            var previousStatus = claim.Status;
            var now = UtcNow;
            var termEnd = claim.TermEnd.Value;
            if (previousStatus == ClaimStatus.Draft)
            {
                var today = DateOnly.FromDateTime(now);
                if (today < termEnd)
                {
                    throw new InvalidOperationException("The term has not ended yet. You can submit this claim once the term ends.");
                }

                if (today > termEnd.AddDays(60))
                {
                    throw new InvalidOperationException("More than 60 days have passed since the term ended, so this claim can no longer be submitted.");
                }

                claim.WasSubmittedTimely = true;
                claim.SubmittedAt = now;
            }
            else if (!claim.WasSubmittedTimely)
            {
                throw new InvalidOperationException("A returned claim can only be resubmitted after the deadline if it was initially submitted on time.");
            }

            var duplicate = _claims
                .Where(other => other.Id != claim.Id &&
                                other.EmployeeId == claim.EmployeeId &&
                                other.AcademicTerm == claim.AcademicTerm &&
                                other.TermStart == claim.TermStart &&
                                other.TermEnd == claim.TermEnd &&
                                other.Status is not (ClaimStatus.Draft or ClaimStatus.Denied))
                .SelectMany(other => other.Courses)
                .Any(existing => claim.Courses.Any(course =>
                    ((!string.IsNullOrWhiteSpace(course.CourseCode) &&
                      string.Equals(existing.CourseCode, course.CourseCode, StringComparison.OrdinalIgnoreCase)) ||
                     string.Equals(existing.Title, course.Title, StringComparison.OrdinalIgnoreCase)) &&
                    existing.TuitionPaid == course.TuitionPaid &&
                    existing.MandatoryFeesPaid == course.MandatoryFeesPaid));
            if (duplicate)
            {
                throw new InvalidOperationException("This claim includes an expense already on another of your claims for the same term.");
            }

            if (previousStatus == ClaimStatus.ReturnedByManager)
            {
                claim.Status = ClaimStatus.SubmittedToManager;
                claim.ActionNeeded = "Manager review";
            }
            else if (previousStatus == ClaimStatus.ReturnedByBenefits && !claim.RequiresManagerReview)
            {
                claim.Status = ClaimStatus.AwaitingBenefits;
                claim.ActionNeeded = "HR Benefits review";
            }
            else
            {
                claim.Status = ClaimStatus.SubmittedToManager;
                claim.ActionNeeded = "Manager review";
            }

            claim.ReturnReason = null;
            claim.PaymentEvidenceVerified = false;
            claim.CompletionEvidenceVerified = false;
            claim.RequiresManagerReview = false;
            var submitAction = previousStatus == ClaimStatus.Draft ? "Submitted claim" : "Resubmitted claim";
            AddEvent(claim, actor, submitAction, fromStatus: previousStatus, toStatus: claim.Status);
            await SaveAsync();
            return Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim> ReviewByManagerAsync(string id, string action, string reason, string actor)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = Find(id);
            if (claim.Status != ClaimStatus.SubmittedToManager)
            {
                throw new InvalidOperationException("This claim is not waiting for manager review.");
            }

            if (action is "return" or "decline" && string.IsNullOrWhiteSpace(reason))
            {
                throw new InvalidOperationException("Provide a reason for returning or declining a claim.");
            }

            var now = UtcNow;
            var previousStatus = claim.Status;
            if (action == "endorse")
            {
                claim.Status = ClaimStatus.AwaitingBenefits;
                claim.ActionNeeded = "HR Benefits review";
                claim.ReviewedBy = actor;
                claim.ReviewedAt = now;
                AddEvent(claim, actor, "Endorsed educational purpose", reason, previousStatus, claim.Status);
            }
            else if (action == "return")
            {
                claim.Status = ClaimStatus.ReturnedByManager;
                claim.ReturnReason = reason.Trim();
                claim.ActionNeeded = "Employee correction";
                claim.ReviewedBy = actor;
                claim.ReviewedAt = now;
                AddEvent(claim, actor, "Returned for correction", reason.Trim(), previousStatus, claim.Status);
            }
            else if (action == "decline")
            {
                claim.Status = ClaimStatus.Denied;
                claim.DecisionReason = reason.Trim();
                claim.ActionNeeded = null;
                claim.DeniedAt = now;
                claim.ReviewedBy = actor;
                claim.ReviewedAt = now;
                AddEvent(claim, actor, "Declined claim", reason.Trim(), previousStatus, claim.Status);
            }
            else
            {
                throw new InvalidOperationException("Choose endorse, return, or decline.");
            }

            await SaveAsync();
            return Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim> ReviewByBenefitsAsync(
        string id,
        string action,
        bool paymentVerified,
        bool completionVerified,
        decimal[]? verifiedCosts,
        string reason,
        string actor)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = Find(id);
            if (claim.Status != ClaimStatus.AwaitingBenefits)
            {
                throw new InvalidOperationException("This claim is not waiting for HR Benefits review.");
            }

            if (action is "return" or "deny" && string.IsNullOrWhiteSpace(reason))
            {
                throw new InvalidOperationException("Provide a reason for returning or denying a claim.");
            }

            var now = UtcNow;
            var previousStatus = claim.Status;
            if (action == "return")
            {
                claim.PaymentEvidenceVerified = paymentVerified;
                claim.CompletionEvidenceVerified = completionVerified;
                claim.Status = ClaimStatus.ReturnedByBenefits;
                claim.ReturnReason = reason.Trim();
                claim.ActionNeeded = "Employee correction";
                claim.ReviewedBy = actor;
                claim.ReviewedAt = now;
                AddEvent(claim, actor, "Returned for correction", reason.Trim(), previousStatus, claim.Status);
            }
            else if (action == "deny")
            {
                claim.PaymentEvidenceVerified = paymentVerified;
                claim.CompletionEvidenceVerified = completionVerified;
                claim.Status = ClaimStatus.Denied;
                claim.DecisionReason = reason.Trim();
                claim.ActionNeeded = null;
                claim.DeniedAt = now;
                claim.ReviewedBy = actor;
                claim.ReviewedAt = now;
                AddEvent(claim, actor, "Denied claim", reason.Trim(), previousStatus, claim.Status);
            }
            else if (action == "approve")
            {
                if (!paymentVerified || !completionVerified)
                {
                    throw new InvalidOperationException("Verify proof of payment and passing-grade evidence before approving.");
                }

                if (verifiedCosts is null)
                {
                    throw new InvalidOperationException("Enter a verified eligible amount for every course before approving.");
                }

                ValidateAndApplyVerifiedCosts(claim, verifiedCosts);

                var estimate = CalculateEstimate(claim);
                claim.PaymentEvidenceVerified = paymentVerified;
                claim.CompletionEvidenceVerified = completionVerified;
                claim.ReviewedBy = actor;
                claim.ReviewedAt = now;
                if (estimate.PotentialApproval <= 0)
                {
                    claim.Status = ClaimStatus.Denied;
                    claim.DeniedAt = now;
                    claim.DecisionReason = string.IsNullOrWhiteSpace(reason)
                        ? estimate.EligibleAmount <= 0
                            ? "No eligible costs remain after course and evidence review."
                            : "No unused term or annual benefit allowance remains."
                        : reason.Trim();
                    claim.ActionNeeded = null;
                    AddEvent(claim, actor, "Denied claim", claim.DecisionReason, previousStatus, claim.Status);
                }
                else
                {
                    claim.Status = ClaimStatus.ApprovedAwaitingPayment;
                    claim.ApprovedAmount = estimate.PotentialApproval;
                    claim.ApprovedAt = now;
                    claim.ActionNeeded = "Payroll payment confirmation";
                    claim.DecisionReason = BuildApprovalReason(claim, estimate, reason);
                    AddEvent(claim, actor, "Approved claim", claim.DecisionReason, previousStatus, claim.Status);
                }
            }
            else
            {
                throw new InvalidOperationException("Choose approve, return, or deny.");
            }

            await SaveAsync();
            return Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim> ReviewByAdminAsync(
        string id,
        string action,
        bool? paymentVerified,
        bool? completionVerified,
        decimal[]? verifiedCosts,
        string? reason,
        string actor)
    {
        var resolvedActor = string.IsNullOrWhiteSpace(actor) ? "Admin" : actor.Trim();
        var normalizedAction = action?.Trim().ToLowerInvariant() ?? "";

        await _gate.WaitAsync();
        try
        {
            var claim = Find(id);
            if (!claim.IsAwaitingReview)
            {
                throw new InvalidOperationException("Only submitted claims awaiting review can be approved, denied, or returned.");
            }

            if (normalizedAction is "return" or "deny" && string.IsNullOrWhiteSpace(reason))
            {
                throw new InvalidOperationException(
                    normalizedAction == "deny"
                        ? "A denial reason is required."
                        : "Provide a reason for returning a claim for correction.");
            }

            var now = UtcNow;
            var previousStatus = claim.Status;

            if (paymentVerified.HasValue)
            {
                claim.PaymentEvidenceVerified = paymentVerified.Value;
            }

            if (completionVerified.HasValue)
            {
                claim.CompletionEvidenceVerified = completionVerified.Value;
            }

            if (normalizedAction == "deny")
            {
                var trimmedReason = reason!.Trim();
                claim.Status = ClaimStatus.Denied;
                claim.DecisionReason = trimmedReason;
                claim.ReturnReason = null;
                claim.ActionNeeded = null;
                claim.DeniedAt = now;
                claim.ReviewedBy = resolvedActor;
                claim.ReviewedAt = now;
                AddEvent(claim, resolvedActor, "Denied claim", trimmedReason, previousStatus, claim.Status);
            }
            else if (normalizedAction == "return")
            {
                var trimmedReason = reason!.Trim();
                claim.Status = previousStatus == ClaimStatus.SubmittedToManager
                    ? ClaimStatus.ReturnedByManager
                    : ClaimStatus.ReturnedByBenefits;
                claim.ReturnReason = trimmedReason;
                claim.DecisionReason = null;
                claim.ActionNeeded = "Employee correction";
                claim.ReviewedBy = resolvedActor;
                claim.ReviewedAt = now;
                AddEvent(claim, resolvedActor, "Returned for correction", trimmedReason, previousStatus, claim.Status);
            }
            else if (normalizedAction == "approve")
            {
                if (verifiedCosts is not null)
                {
                    ValidateAndApplyVerifiedCosts(claim, verifiedCosts);
                }

                var estimate = CalculateEstimate(claim);
                if (estimate.PotentialApproval <= 0)
                {
                    throw new InvalidOperationException(
                        estimate.EligibleAmount <= 0
                            ? "This claim has $0.00 in eligible costs and cannot be approved. Deny or return it instead."
                            : "No unused term or annual benefit allowance remains for this employee. Deny or return the claim instead.");
                }

                claim.Status = ClaimStatus.ApprovedAwaitingPayment;
                claim.ApprovedAmount = estimate.PotentialApproval;
                claim.ApprovedAt = now;
                claim.DeniedAt = null;
                claim.ReturnReason = null;
                claim.ActionNeeded = "Payroll payment confirmation";
                claim.DecisionReason = BuildApprovalReason(claim, estimate, reason ?? "");
                claim.ReviewedBy = resolvedActor;
                claim.ReviewedAt = now;
                AddEvent(claim, resolvedActor, "Approved claim", claim.DecisionReason, previousStatus, claim.Status);
            }
            else
            {
                throw new InvalidOperationException("Choose approve, deny, or return.");
            }

            await SaveAsync();
            return Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<TuitionClaim> RecordPaymentAsync(
        string id,
        decimal amount,
        DateOnly? paymentDate,
        string reference,
        string issue,
        string actor)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = Find(id);
            if (claim.Status != ClaimStatus.ApprovedAwaitingPayment)
            {
                throw new InvalidOperationException("Only approved claims awaiting payment can be reconciled.");
            }

            if (string.IsNullOrWhiteSpace(issue))
            {
                if (amount <= 0 || amount != claim.ApprovedAmount)
                {
                    throw new InvalidOperationException("Enter the full approved amount to confirm payment.");
                }

                if (paymentDate is null || string.IsNullOrWhiteSpace(reference))
                {
                    throw new InvalidOperationException("Enter the payment date and payroll reference.");
                }

                var previousStatus = claim.Status;
                claim.PaidAmount = amount;
                claim.PaidAt = paymentDate.Value.ToDateTime(TimeOnly.MinValue);
                claim.PaymentReference = reference.Trim();
                claim.PaymentIssue = null;
                claim.Status = ClaimStatus.Paid;
                claim.ActionNeeded = null;
                AddEvent(claim, actor, "Confirmed payment", $"${amount:N2} on {paymentDate:yyyy-MM-dd}; reference {reference.Trim()}", previousStatus, claim.Status);
            }
            else
            {
                claim.PaymentIssue = issue.Trim();
                claim.ActionNeeded = "Payroll follow-up";
                AddEvent(claim, actor, "Payment issue recorded", issue.Trim(), claim.Status, claim.Status);
            }

            await SaveAsync();
            return Clone(claim);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ApprovalEstimate> GetApprovalEstimateAsync(string id)
    {
        await _gate.WaitAsync();
        try
        {
            return CalculateEstimate(Find(id));
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Returns the employee's other non-draft claims in the same academic term or benefit year,
    /// excluding the claim under review.
    /// </summary>
    public async Task<IReadOnlyList<TuitionClaim>> GetPriorClaimsForReviewAsync(string id)
    {
        await _gate.WaitAsync();
        try
        {
            var claim = Find(id);
            var benefitYear = GetBenefitYear(claim);

            return _claims
                .Where(item =>
                    item.Id != claim.Id &&
                    item.IsFiledBy(claim.EmployeeId) &&
                    item.Status != ClaimStatus.Draft &&
                    (IsSameTerm(item, claim) ||
                     (benefitYear.HasValue && GetBenefitYear(item) == benefitYear.Value)))
                .OrderByDescending(item => IsSameTerm(item, claim))
                .ThenByDescending(item => item.TermEnd ?? item.TermStart ?? DateOnly.MinValue)
                .ThenByDescending(item => item.LastActivityAt)
                .ThenByDescending(item => item.Reference)
                .Select(Clone)
                .ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(string Path, string FileName)?> GetDocumentAsync(string claimId, string documentId)
    {
        await _gate.WaitAsync();
        try
        {
            var document = Find(claimId).Documents.FirstOrDefault(item => item.Id == documentId);
            if (document?.StorageName is null)
            {
                return null;
            }

            return (Path.Combine(_documentPath, document.StorageName), document.FileName);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The benefit allowance consumed by a Claim (only Approved awaiting payment or Paid Claims consume allowance).</summary>
    public static decimal AllowanceConsumedAmount(TuitionClaim claim) => claim.Status switch
    {
        ClaimStatus.ApprovedAwaitingPayment => claim.ApprovedAmount ?? 0m,
        ClaimStatus.Paid => claim.PaidAmount > 0 ? claim.PaidAmount : (claim.ApprovedAmount ?? 0m),
        _ => 0m
    };

    /// <summary>Whether two Claims belong to the same academic term (matching trimmed term name and term dates).</summary>
    public static bool IsSameTerm(TuitionClaim first, TuitionClaim second) =>
        string.Equals(first.AcademicTerm.Trim(), second.AcademicTerm.Trim(), StringComparison.OrdinalIgnoreCase) &&
        first.TermStart == second.TermStart &&
        first.TermEnd == second.TermEnd;

    /// <summary>Resolves the calendar benefit year of a Claim from its term dates or term name.</summary>
    public static int? GetBenefitYear(TuitionClaim claim)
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
        return match.Success && int.TryParse(match.Value, out var parsedYear)
            ? parsedYear
            : null;
    }

    private ApprovalEstimate CalculateEstimate(TuitionClaim claim)
    {
        var benefitYear = GetBenefitYear(claim);
        var approvedClaims = _claims.Where(item =>
            item.Id != claim.Id &&
            item.IsFiledBy(claim.EmployeeId) &&
            AllowanceConsumedAmount(item) > 0);
        var annualUsed = benefitYear is null
            ? 0
            : approvedClaims
                .Where(item => GetBenefitYear(item) == benefitYear)
                .Sum(AllowanceConsumedAmount);
        var termUsed = approvedClaims
            .Where(item => IsSameTerm(item, claim))
            .Sum(AllowanceConsumedAmount);
        var termAvailable = Math.Max(0, TermLimit - termUsed);
        var annualAvailable = Math.Max(0, AnnualLimit - annualUsed);
        return new ApprovalEstimate(
            claim.EligibleAmount,
            termUsed,
            annualUsed,
            termAvailable,
            annualAvailable,
            Math.Min(claim.EligibleAmount, Math.Min(termAvailable, annualAvailable)));
    }

    private static string BuildApprovalReason(TuitionClaim claim, ApprovalEstimate estimate, string reason)
    {
        var explanation = estimate.PotentialApproval < estimate.EligibleAmount
            ? $"Approved eligible costs of ${estimate.EligibleAmount:N2}, limited to ${estimate.PotentialApproval:N2} by remaining term or annual allowance."
            : estimate.EligibleAmount < claim.RequestedAmount
                ? $"Approved ${estimate.PotentialApproval:N2} of ${claim.RequestedAmount:N2} claimed; some costs or courses were not eligible."
                : $"Approved ${estimate.PotentialApproval:N2}.";
        return string.IsNullOrWhiteSpace(reason) ? explanation : $"{explanation} Reviewer note: {reason.Trim()}";
    }

    private async Task SaveAsync()
    {
        var temporaryPath = $"{_dataPath}.tmp";
        await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(_claims, _jsonOptions));
        File.Move(temporaryPath, _dataPath, true);
    }

    private TuitionClaim Find(string id) =>
        _claims.FirstOrDefault(item => item.Id == id)
        ?? throw new InvalidOperationException("The requested claim could not be found.");

    private static bool HasSubstantiveChanges(TuitionClaim current, TuitionClaim input) =>
        !string.Equals(current.WorkPurpose?.Trim() ?? "", input.WorkPurpose?.Trim() ?? "", StringComparison.Ordinal) ||
        current.Courses.Count != input.Courses.Count ||
        current.Courses.Zip(input.Courses).Any(pair =>
            !string.Equals(pair.First.CourseCode?.Trim() ?? "", pair.Second.CourseCode?.Trim() ?? "", StringComparison.Ordinal) ||
            !string.Equals(pair.First.Title?.Trim() ?? "", pair.Second.Title?.Trim() ?? "", StringComparison.Ordinal));

    private DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

    private static void ValidateAndApplyVerifiedCosts(TuitionClaim claim, decimal[] verifiedCosts)
    {
        if (verifiedCosts.Length != claim.Courses.Count)
        {
            throw new InvalidOperationException("Enter a verified eligible amount for every course before approving.");
        }

        for (var index = 0; index < claim.Courses.Count; index++)
        {
            var course = claim.Courses[index];
            var verifiedCost = verifiedCosts[index];
            if (verifiedCost < 0 || verifiedCost > course.CalculatedEligibleAmount ||
                (!course.HasQualifyingGrade && verifiedCost != 0))
            {
                throw new InvalidOperationException($"The verified amount for {course.Title} must be between $0 and its eligible cost, and must be $0 when the grade does not qualify.");
            }
        }

        for (var index = 0; index < claim.Courses.Count; index++)
        {
            claim.Courses[index].VerifiedEligibleAmount = verifiedCosts[index];
        }
    }

    private void AddEvent(
        TuitionClaim claim,
        string actor,
        string action,
        string? reason = null,
        ClaimStatus? fromStatus = null,
        ClaimStatus? toStatus = null) =>
        claim.History.Add(new ClaimEvent
        {
            At = UtcNow,
            Actor = actor,
            Action = action,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Reason = reason
        });

    private static int ReferenceNumber(string reference) =>
        reference.StartsWith("TR-", StringComparison.OrdinalIgnoreCase) &&
        int.TryParse(reference.AsSpan(3), out var number)
            ? number
            : 1000;

    private TuitionClaim Clone(TuitionClaim claim) =>
        JsonSerializer.Deserialize<TuitionClaim>(JsonSerializer.Serialize(claim, _jsonOptions), _jsonOptions)!;

    private List<TuitionClaim> CreateSampleClaims()
    {
        var jordan = SampleClaim(
            "TR-1041", "MP-1001", "Jordan Ellis", "Data Services", "Dana Brooks",
            "Prairie State University", "Fall 2026", new DateOnly(2026, 8, 24), new DateOnly(2026, 12, 18),
            "Build data analysis and project planning skills for the department's reporting modernization.",
            ClaimStatus.SubmittedToManager,
            [
                new CourseCharge { CourseCode = "DA-210", Title = "Data Analytics", TuitionPaid = 2100, Grade = "A" },
                new CourseCharge { CourseCode = "PM-305", Title = "Project Management", TuitionPaid = 1450, MandatoryFeesPaid = 150, Grade = "B+" }
            ],
            null);
        jordan.Documents =
        [
            SampleDocument("Payment", "Fall 2026 itemized tuition receipt", "Payment amount shown for both courses."),
            SampleDocument("Completion", "Fall 2026 grade report", "Passing grades shown for both courses.")
        ];
        jordan.SubmittedAt = new DateTime(2026, 12, 20, 15, 30, 0, DateTimeKind.Utc);
        jordan.WasSubmittedTimely = true;
        jordan.ActionNeeded = "Manager review";
        jordan.History.Add(new ClaimEvent { At = jordan.SubmittedAt.Value, Actor = "Jordan Ellis", Action = "Submitted claim" });

        var alex = SampleClaim(
            "TR-1042", "MP-1002", "Alex Vega", "Operations", "Dana Brooks",
            "West Ridge College", "Fall 2026", new DateOnly(2026, 8, 24), new DateOnly(2026, 12, 18),
            "Use advanced operations coursework in the employee's development plan.",
            ClaimStatus.AwaitingBenefits,
            [new CourseCharge { CourseCode = "OPS-410", Title = "Operations Strategy", TuitionPaid = 4500, Grade = "A-" }],
            null);
        alex.Documents =
        [
            SampleDocument("Payment", "Operations Strategy receipt", "Itemized paid receipt."),
            SampleDocument("Completion", "Operations Strategy grade report", "Passing grade.")
        ];
        alex.PaymentEvidenceVerified = true;
        alex.CompletionEvidenceVerified = true;
        alex.WasSubmittedTimely = true;
        alex.SubmittedAt = new DateTime(2026, 12, 20, 16, 0, 0, DateTimeKind.Utc);
        alex.ActionNeeded = "HR Benefits review";
        alex.History.Add(new ClaimEvent { At = alex.SubmittedAt.Value, Actor = "Alex Vega", Action = "Submitted claim" });
        alex.History.Add(new ClaimEvent { At = alex.SubmittedAt.Value.AddHours(2), Actor = "Dana Brooks", Action = "Endorsed educational purpose" });

        var morgan = SampleClaim(
            "TR-1043", "MP-1003", "Morgan Shaw", "Engineering", "Samir Patel",
            "Central Plains University", "Fall 2026", new DateOnly(2026, 8, 24), new DateOnly(2026, 12, 18),
            "Improve technical writing for engineering project documentation.",
            ClaimStatus.AwaitingBenefits,
            [new CourseCharge { CourseCode = "EN-220", Title = "Technical Writing", TuitionPaid = 1700, Grade = "B" }],
            null);
        morgan.Documents =
        [
            SampleDocument("Payment", "Technical Writing receipt", "Receipt does not show that the bill was paid."),
            SampleDocument("Completion", "Technical Writing grade report", "Passing grade.")
        ];
        morgan.WasSubmittedTimely = true;
        morgan.SubmittedAt = new DateTime(2026, 12, 20, 14, 0, 0, DateTimeKind.Utc);
        morgan.ActionNeeded = "HR Benefits review";
        morgan.History.Add(new ClaimEvent { At = morgan.SubmittedAt.Value, Actor = "Morgan Shaw", Action = "Submitted claim" });

        var alexSpring = PaidSample(
            "TR-1030", "MP-1002", "Alex Vega", "Operations", "Dana Brooks",
            "West Ridge College", "Spring 2026", new DateOnly(2026, 1, 12), new DateOnly(2026, 5, 15), 3000);
        var alexSummer = PaidSample(
            "TR-1035", "MP-1002", "Alex Vega", "Operations", "Dana Brooks",
            "West Ridge College", "Summer 2026", new DateOnly(2026, 5, 25), new DateOnly(2026, 8, 14), 2300);
        var alexPriorFall = PaidSample(
            "TR-1038", "MP-1002", "Alex Vega", "Operations", "Dana Brooks",
            "West Ridge College", "Fall 2026", new DateOnly(2026, 8, 24), new DateOnly(2026, 12, 18), 1200);
        var taylor = SampleClaim(
            "TR-1044", "MP-1004", "Taylor Quinn", "Finance", "Dana Brooks",
            "Lakeside University", "Fall 2026", new DateOnly(2026, 8, 24), new DateOnly(2026, 12, 18),
            "Complete accounting coursework aligned with the finance development plan.",
            ClaimStatus.ApprovedAwaitingPayment,
            [new CourseCharge { CourseCode = "AC-201", Title = "Financial Accounting", TuitionPaid = 980, Grade = "A" }],
            980);
        taylor.Documents =
        [
            SampleDocument("Payment", "Financial Accounting receipt", "Sample paid receipt."),
            SampleDocument("Completion", "Financial Accounting grade report", "Sample passing grade.")
        ];
        taylor.PaymentEvidenceVerified = true;
        taylor.CompletionEvidenceVerified = true;
        taylor.ApprovedAt = new DateTime(2026, 12, 22, 16, 0, 0, DateTimeKind.Utc);
        taylor.ActionNeeded = "Payroll payment confirmation";
        taylor.History.Add(new ClaimEvent { At = taylor.ApprovedAt.Value, Actor = "HR Benefits", Action = "Approved claim", Reason = "Approved $980.00." });

        return [jordan, alex, morgan, alexSpring, alexSummer, alexPriorFall, taylor];
    }

    private TuitionClaim PaidSample(
        string reference,
        string employeeId,
        string employeeName,
        string department,
        string manager,
        string school,
        string term,
        DateOnly termStart,
        DateOnly termEnd,
        decimal amount)
    {
        var claim = SampleClaim(
            reference, employeeId, employeeName, department, manager, school, term, termStart, termEnd,
            "Prior approved reimbursement.", ClaimStatus.Paid,
            [new CourseCharge { Title = "Completed course", TuitionPaid = amount, Grade = "B" }],
            amount);
        claim.PaidAmount = amount;
        claim.PaidAt = new DateTime(termEnd.Year, termEnd.Month, Math.Min(termEnd.Day + 15, DateTime.DaysInMonth(termEnd.Year, termEnd.Month)), 0, 0, 0, DateTimeKind.Utc);
        claim.PaymentReference = $"PAY-{reference}";
        return claim;
    }

    private TuitionClaim SampleClaim(
        string reference,
        string employeeId,
        string employeeName,
        string department,
        string manager,
        string school,
        string term,
        DateOnly termStart,
        DateOnly termEnd,
        string purpose,
        ClaimStatus status,
        List<CourseCharge> courses,
        decimal? approvedAmount)
    {
        var now = UtcNow;
        return new TuitionClaim
        {
            Id = Guid.NewGuid().ToString("N"),
            Reference = reference,
            EmployeeId = employeeId,
            EmployeeName = employeeName,
            Department = department,
            ManagerName = manager,
            HireDate = new DateOnly(2018, 6, 1),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = school,
            AcademicTerm = term,
            TermStart = termStart,
            TermEnd = termEnd,
            WorkPurpose = purpose,
            Status = status,
            Courses = courses,
            ApprovedAmount = approvedAmount,
            CreatedAt = now
        };
    }

    private static ClaimDocument SampleDocument(string kind, string fileName, string note) =>
        new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = kind,
            FileName = fileName,
            Note = note,
            IsSample = true
        };

    [GeneratedRegex(@"\b(?:19|20)\d{2}\b")]
    private static partial Regex YearRegex();
}
