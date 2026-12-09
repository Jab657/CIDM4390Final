using System.Text;
using CIDM4390Final.Domain;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using AdminIndexModel = CIDM4390Final.Pages.AdminPortal.IndexModel;
using AdminReviewModel = CIDM4390Final.Pages.AdminPortal.ReviewModel;

namespace CIDM4390Final.Tests;

public sealed class AdminReviewTests
{
    [Theory]
    [InlineData(ClaimStatus.SubmittedToManager)]
    [InlineData(ClaimStatus.AwaitingBenefits)]
    public async Task ReviewByAdminAsync_ApprovesSubmittedClaim_AndRecordsActorTimestampAndStatusChange(ClaimStatus initialStatus)
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var claim = await CreateSubmittedClaimAsync(store, initialStatus);

        var approved = await store.ReviewByAdminAsync(
            claim.Id,
            "approve",
            paymentVerified: true,
            completionVerified: true,
            verifiedCosts: null,
            reason: "Verified tuition and grade",
            actor: "admin");

        Assert.Equal(ClaimStatus.ApprovedAwaitingPayment, approved.Status);
        Assert.Equal(1500m, approved.ApprovedAmount);
        Assert.Equal("admin", approved.ReviewedBy);
        Assert.NotNull(approved.ApprovedAt);
        Assert.NotNull(approved.ReviewedAt);
        Assert.Contains("Verified tuition and grade", approved.DecisionReason);

        var lastEvent = approved.History.Last();
        Assert.Equal("admin", lastEvent.Actor);
        Assert.Equal("Approved claim", lastEvent.Action);
        Assert.Equal(initialStatus, lastEvent.FromStatus);
        Assert.Equal(ClaimStatus.ApprovedAwaitingPayment, lastEvent.ToStatus);
        Assert.Contains("Verified tuition and grade", lastEvent.Reason);
    }

    [Fact]
    public async Task ReviewByAdminAsync_DenyRequiresReason_AndUpdatesStatusAndHistory()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var claim = await CreateSubmittedClaimAsync(store, ClaimStatus.AwaitingBenefits);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReviewByAdminAsync(claim.Id, "deny", null, null, null, "   ", "admin"));

        var denied = await store.ReviewByAdminAsync(claim.Id, "deny", null, null, null, "Missing itemized payment receipt", "admin");

        Assert.Equal(ClaimStatus.Denied, denied.Status);
        Assert.Equal("Missing itemized payment receipt", denied.DecisionReason);
        Assert.Equal("admin", denied.ReviewedBy);
        Assert.NotNull(denied.DeniedAt);
        Assert.NotNull(denied.ReviewedAt);

        var lastEvent = denied.History.Last();
        Assert.Equal("admin", lastEvent.Actor);
        Assert.Equal("Denied claim", lastEvent.Action);
        Assert.Equal(ClaimStatus.AwaitingBenefits, lastEvent.FromStatus);
        Assert.Equal(ClaimStatus.Denied, lastEvent.ToStatus);
        Assert.Equal("Missing itemized payment receipt", lastEvent.Reason);
    }

    [Fact]
    public async Task ReviewByAdminAsync_ReturnRequiresReason_AndTargetsCorrectReturnedStatus()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var mgrClaim = await CreateSubmittedClaimAsync(store, ClaimStatus.SubmittedToManager);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReviewByAdminAsync(mgrClaim.Id, "return", null, null, null, "", "admin"));

        var returned = await store.ReviewByAdminAsync(mgrClaim.Id, "return", null, null, null, "Attach clearer grade report", "admin");
        Assert.Equal(ClaimStatus.ReturnedByManager, returned.Status);
        Assert.Equal("Attach clearer grade report", returned.ReturnReason);
        Assert.Equal(ClaimStatus.ReturnedByManager, returned.History.Last().ToStatus);
    }

    [Fact]
    public async Task ReviewByAdminAsync_RejectsClaimsNotAwaitingReview()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var allClaims = await store.GetClaimsAsync();
        var paidClaim = allClaims.First(c => c.Status == ClaimStatus.Paid);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReviewByAdminAsync(paidClaim.Id, "approve", null, null, null, null, "admin"));
    }

    [Fact]
    public async Task AdminIndexModel_LoadsAwaitingReviewQueue_AllClaimsHistory_AndFilters()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var page = new AdminIndexModel(store)
        {
            StatusFilter = ClaimStatus.AwaitingBenefits,
            Search = "Morgan"
        };
        PageTestHelper.AttachHttpContext(page, PageTestHelper.CreateUser("admin", Role.Admin));

        await page.OnGetAsync();

        Assert.NotEmpty(page.PendingReviewClaims);
        Assert.All(page.PendingReviewClaims, c => Assert.True(c.IsAwaitingReview));
        var filtered = Assert.Single(page.FilteredClaims);
        Assert.Equal("Morgan Shaw", filtered.EmployeeName);
        Assert.NotEmpty(page.ActivityLog);
        Assert.All(page.ActivityLog, e => Assert.Equal("Morgan Shaw", e.EmployeeName));
    }

    [Fact]
    public async Task AdminReviewModel_ValidatesDenialReason_AndServesUploadedAttachment()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var claim = await CreateSubmittedClaimAsync(store, ClaimStatus.SubmittedToManager);
        var docId = claim.Documents.First(d => !string.IsNullOrWhiteSpace(d.StorageName)).Id;

        var adminUser = PageTestHelper.CreateUser("admin", Role.Admin, employeeName: "Admin Reviewer");

        // Missing denial reason returns Page with ModelState error
        var denyFailPage = new AdminReviewModel(store)
        {
            Id = claim.Id,
            Action = "deny",
            Reason = ""
        };
        PageTestHelper.AttachHttpContext(denyFailPage, adminUser);

        var failResult = await denyFailPage.OnPostAsync();
        Assert.IsType<PageResult>(failResult);
        Assert.False(denyFailPage.ModelState.IsValid);

        // Attachment download works
        var docPage = new AdminReviewModel(store) { Id = claim.Id };
        PageTestHelper.AttachHttpContext(docPage, adminUser);
        var docResult = await docPage.OnGetDocumentAsync(docId);
        var fileResult = Assert.IsType<PhysicalFileResult>(docResult);
        Assert.Equal("application/pdf", fileResult.ContentType);

        // Valid approve redirects and updates EmployeePortalService view
        var approvePage = new AdminReviewModel(store)
        {
            Id = claim.Id,
            Action = "approve",
            Reason = "Looks good"
        };
        PageTestHelper.AttachHttpContext(approvePage, adminUser);
        var redirect = Assert.IsType<RedirectToPageResult>(await approvePage.OnPostAsync());
        Assert.Equal("/Admin/Review", redirect.PageName);

        var portalService = new EmployeePortalService(store);
        var employeePortal = await portalService.GetEmployeePortalAsync(claim.EmployeeId, claim.EmployeeName, new PortalQuery());
        var record = Assert.Single(employeePortal.Records, r => r.Id == claim.Id);
        Assert.Equal(PortalStatus.Approved, record.Status);
        Assert.Equal("Admin Reviewer", record.ReviewedBy);
        Assert.NotNull(record.History);
        Assert.Contains(record.History!, e => e.Action == "Approved claim" && e.Actor == "Admin Reviewer");
    }

    private static async Task<TuitionClaim> CreateSubmittedClaimAsync(TuitionClaimStore store, ClaimStatus targetStatus)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var draft = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-3001",
            EmployeeName = "Sam Rivera",
            Department = "IT",
            ManagerName = "Dana Brooks",
            HireDate = today.AddYears(-2),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "State Tech",
            AcademicTerm = "Fall 2026",
            TermStart = today.AddDays(-90),
            TermEnd = today.AddDays(-5),
            WorkPurpose = "Systems engineering coursework",
            Courses = [new CourseCharge { CourseCode = "SE-401", Title = "Systems Architecture", TuitionPaid = 1500m, Grade = "A" }]
        }, "Sam Rivera");

        await using (var payStream = new MemoryStream(Encoding.UTF8.GetBytes("pdf-receipt")))
        {
            await store.AddEvidenceAsync(draft.Id, "Payment", "receipt.pdf", payStream, payStream.Length, "Sam Rivera");
        }
        await using (var gradeStream = new MemoryStream(Encoding.UTF8.GetBytes("png-grade")))
        {
            await store.AddEvidenceAsync(draft.Id, "Completion", "grade.png", gradeStream, gradeStream.Length, "Sam Rivera");
        }

        var submitted = await store.SubmitAsync(draft.Id, "Sam Rivera");
        if (targetStatus == ClaimStatus.AwaitingBenefits)
        {
            submitted = await store.ReviewByManagerAsync(draft.Id, "endorse", "Aligned", "Dana Brooks");
        }

        return submitted;
    }
}
