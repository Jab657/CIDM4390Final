using CIDM4390Final.Auth;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// What the new Claim form and a Draft's edit form share: the fields, the attached documents, Save draft,
/// which saves the fields and then attaches any uploaded files, and Submit, which does the same and then submits.
/// </summary>
[RequestSizeLimit(MaxRequestBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
public abstract class ClaimFormPage(
    EmployeeDirectory employees,
    TuitionClaimStore claims,
    EmployeePortalService portalService) : PageModel
{
    // Room for a full set of documents at the largest size, plus the form's own fields.
    private const long MaxRequestBytes = 2 * TuitionClaim.MaxDocumentsPerKind * TuitionClaim.MaxDocumentBytes + 1024 * 1024;

    /// <summary>What the Employee typed and chose to upload. Holds no employee identifier: the Claim's owner is always the signed-in Employee.</summary>
    [BindProperty]
    public ClaimForm Input { get; set; } = new();

    /// <summary>The signed-in Employee, or <c>null</c> when the Standard User has no employee record.</summary>
    public Employee? Employee { get; private set; }

    /// <summary>The Draft this form saves to, as last read from the Claim store; <c>null</c> until it is first saved.</summary>
    public TuitionClaim? Draft { get; protected set; }

    /// <summary>The documents of this type attached to the Draft so far.</summary>
    public IEnumerable<ClaimDocument> DocumentsOf(string kind) => Draft?.DocumentsOf(kind) ?? [];

    /// <summary>The Employee's remaining term and calendar-year allowances for the form context.</summary>
    public AllowanceSummary? Allowance { get; private set; }

    public AllowanceSummaryView? AllowanceView => Allowance is { } allowance
        ? new AllowanceSummaryView(allowance)
        : null;

    public override async Task OnPageHandlerExecutionAsync(
        PageHandlerExecutingContext context,
        PageHandlerExecutionDelegate next)
    {
        var executed = await next();
        if (executed.Result is PageResult && Employee is { } employee)
        {
            Allowance = Draft is not null
                ? await portalService.GetAllowanceSummaryForClaimAsync(Draft)
                : await portalService.GetAllowanceSummaryAsync(employee.EmployeeId);
        }
    }

    /// <summary>Finds the signed-in Employee and says whether there is one.</summary>
    protected async Task<bool> FindEmployeeAsync()
    {
        Employee = await employees.SignedInEmployeeAsync(User);
        return Employee is not null;
    }

    /// <summary>The Claim with this identifier if it is a Draft or returned Claim filed under the signed-in Employee; otherwise <c>null</c>.</summary>
    protected async Task<TuitionClaim?> OwnDraftAsync(string id) =>
        Employee is not null &&
        await claims.GetClaimAsync(id) is { IsEditableByEmployee: true } claim &&
        claim.IsFiledBy(Employee.EmployeeId)
            ? claim
            : null;

    /// <summary>
    /// Handles a post of the form by the signed-in Employee to <see cref="Draft"/>, or to a new Draft when it is <c>null</c>:
    /// adds or removes a course row, removes a document, or saves the Draft and attaches the uploaded files.
    /// </summary>
    protected async Task<IActionResult> PostAsync(string? action)
    {
        var employee = Employee ?? throw new InvalidOperationException("Only an Employee can post the Claim form.");

        if (Input.ApplyRowAction(action))
        {
            // Rows were added or removed: show the form again without saving. The old field values are
            // cleared so each row shows its own values after the rows shift.
            ModelState.Clear();
            return Page();
        }

        if (ClaimForm.DocumentToRemove(action) is { } documentId)
        {
            return await RemoveDocumentAsync(documentId, employee);
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var claim = Input.ToClaim();
        if (Draft is null)
        {
            // The Employee's profile as it is now: later changes to it do not reach this Claim.
            claim.EmployeeId = employee.EmployeeId;
            claim.EmployeeName = employee.Name;
            claim.HireDate = employee.Employment.HireDate;
            claim.EmployeeIsActive = employee.Employment.IsActive;
            claim.EmployeeIsFullTime = employee.Employment.IsFullTime;
            claim.Department = employee.Employment.Department;
            claim.ManagerName = employee.Employment.ManagerName;
        }
        else
        {
            // Same Id, so the store updates this Draft in place; its owner, Reference and documents are kept.
            claim.Id = Draft.Id;
        }

        TuitionClaim saved;
        try
        {
            saved = await claims.SaveDraftAsync(claim, employee.Name);
        }
        catch (InvalidOperationException error)
        {
            if (Draft is not null && await OwnDraftAsync(Draft.Id) is null)
            {
                // Submitted since it was read: it is no longer a Draft.
                return NotFound();
            }

            // A rule the Claim store enforces that the form's own checks did not catch.
            ModelState.AddModelError("", error.Message);
            return Page();
        }

        if (!await AttachUploadsAsync(saved.Id, employee))
        {
            // The rest of the Claim is saved. Show the form again for this Claim, so the next post updates it.
            Draft = await claims.GetClaimAsync(saved.Id);
            var savedLabel = saved.IsReturned
                ? $"Changes to claim {saved.Reference} were saved"
                : $"Draft {saved.Reference} was saved";
            ModelState.AddModelError("", $"{savedLabel}, but some files were not attached.");
            return Page();
        }

        if (action != ClaimForm.SubmitAction)
        {
            var savedBanner = saved.IsReturned
                ? $"Changes to claim {saved.Reference} saved."
                : $"Draft {saved.Reference} saved.";
            ClaimBanner.Show(TempData, savedBanner);
            return RedirectToPage("/User/Index");
        }

        return await SubmitAsync(saved, employee);
    }

    /// <summary>
    /// Submits the Draft just saved, sending it for manager review. When Submit fails the Draft and its documents
    /// are kept, and the form is shown again for that Draft with the reasons.
    /// </summary>
    private async Task<IActionResult> SubmitAsync(TuitionClaim saved, Employee employee)
    {
        foreach (var (field, message) in Input.SubmitErrors())
        {
            ModelState.AddModelError($"{nameof(Input)}.{field}", message);
        }

        if (ModelState.IsValid)
        {
            try
            {
                var wasReturned = saved.IsReturned;
                var submitted = await claims.SubmitAsync(saved.Id, employee.Name);
                var verb = wasReturned ? "resubmitted" : "submitted";
                var destination = submitted.Status == ClaimStatus.AwaitingBenefits
                    ? "awaiting HR Benefits review"
                    : "awaiting manager review";
                ClaimBanner.Show(TempData, $"Claim {submitted.Reference} {verb} — {destination}");
                return RedirectToPage("/User/Index");
            }
            catch (InvalidOperationException error)
            {
                // A rule about the Claim as a whole (dates, documents, eligibility): shown in the summary.
                ModelState.AddModelError("", error.Message);
            }
        }

        // Show the form again for this Draft, so the next post updates it rather than starting another.
        Draft = await claims.GetClaimAsync(saved.Id);
        return Page();
    }

    /// <summary>
    /// Attaches every uploaded file to the Draft. A file the Claim store refuses is not attached, and why is shown
    /// next to its upload field. Says whether every file was attached.
    /// </summary>
    private async Task<bool> AttachUploadsAsync(string claimId, Employee employee)
    {
        var allAttached = true;
        foreach (var (kind, field, files) in Input.Uploads)
        {
            foreach (var file in files)
            {
                var fileName = Path.GetFileName(file.FileName);
                try
                {
                    await using var content = file.OpenReadStream();
                    await claims.AddEvidenceAsync(claimId, kind, fileName, content, file.Length, employee.Name);
                }
                catch (InvalidOperationException error)
                {
                    ModelState.AddModelError($"{nameof(Input)}.{field}", $"{fileName}: {error.Message}");
                    allAttached = false;
                }
            }
        }
        return allAttached;
    }

    /// <summary>Removes a document from the Draft and shows the form again with what was typed, without saving it.</summary>
    private async Task<IActionResult> RemoveDocumentAsync(string documentId, Employee employee)
    {
        if (Draft is null)
        {
            // Nothing is attached before the first save.
            return Page();
        }

        try
        {
            await claims.RemoveDocumentAsync(Draft.Id, documentId, employee.Name);
        }
        catch (InvalidOperationException error)
        {
            if (await OwnDraftAsync(Draft.Id) is null)
            {
                return NotFound();
            }
            ModelState.AddModelError("", error.Message);
        }

        Draft = await claims.GetClaimAsync(Draft.Id);
        return Page();
    }
}
