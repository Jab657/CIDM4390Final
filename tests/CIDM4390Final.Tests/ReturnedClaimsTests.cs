using System.Net;
using CIDM4390Final.Domain;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;
using static CIDM4390Final.Tests.ClaimFormHelpers;

namespace CIDM4390Final.Tests;

public class ReturnedClaimsTests : IClassFixture<AppFactory>
{
    private readonly AppFactory factory;

    public ReturnedClaimsTests(AppFactory factory)
    {
        this.factory = factory;
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));
    }

    private static Dictionary<string, string> CompleteFields(
        string workPurpose = "Supports my data analyst role.",
        string courseCode = "CIDM 4390",
        string courseName = "Database Systems",
        string tuitionPaid = "1200.00",
        string grade = "A") => new()
    {
        ["Input.Institution"] = "West Texas A&M University",
        ["Input.TermName"] = "Fall 2026",
        ["Input.TermStart"] = "2026-08-24",
        ["Input.TermEnd"] = "2026-12-11",
        ["Input.WorkPurpose"] = workPurpose,
        ["Input.Courses[0].CourseCode"] = courseCode,
        ["Input.Courses[0].CourseName"] = courseName,
        ["Input.Courses[0].Grade"] = grade,
        ["Input.Courses[0].TuitionPaid"] = tuitionPaid,
    };

    private static Upload[] BothDocuments(string suffix = "") =>
    [
        Pdf(ProofOfPaymentField, $"receipt{suffix}.pdf"),
        Pdf(CompletionRecordField, $"grades{suffix}.pdf"),
    ];

    private async Task<(HttpClient Client, string Reference, string ClaimId, string EditPath)> CreateSubmittedClaimAsync(
        string username, string employeeId, string employeeName)
    {
        var client = await factory.SignedInEmployeeAsync(username, employeeId, employeeName);
        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(), action: "submit", files: BothDocuments()));
        var reference = Assert.Single(HistoryReferences(dashboard));
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var claim = (await store.GetClaimsAsync()).Single(c => c.Reference == reference);
        return (client, reference, claim.Id, $"{EditClaimPathPrefix}{claim.Id}");
    }

    [Theory]
    [InlineData(ClaimStatus.SubmittedToManager, "Please clarify how this aligns with your role.")]
    [InlineData(ClaimStatus.AwaitingBenefits, "Upload an itemized receipt showing payment was made.")]
    public async Task Returned_claims_link_to_Edit_and_display_ReturnReason(
        ClaimStatus awaitingStatus, string returnReason)
    {
        var suffix = awaitingStatus == ClaimStatus.SubmittedToManager ? "mgr" : "ben";
        var (client, reference, claimId, editPath) = await CreateSubmittedClaimAsync(
            $"ret_link_{suffix}", $"MP-810{(awaitingStatus == ClaimStatus.SubmittedToManager ? 1 : 2)}", "Ada Lee");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();

        if (awaitingStatus == ClaimStatus.AwaitingBenefits)
        {
            await store.ReviewByManagerAsync(claimId, "endorse", "Aligned", "Dana Brooks");
        }

        await store.ReviewByAdminAsync(claimId, "return", null, null, null, returnReason, "Reviewer One");

        var dashboard = await client.GetStringAsync("/User");
        Assert.Equal(editPath, EditLinkFor(dashboard, reference));

        var editResponse = await client.GetAsync(editPath);
        Assert.Equal(HttpStatusCode.OK, editResponse.StatusCode);
        var editHtml = await editResponse.Content.ReadAsStringAsync();
        Assert.Contains(returnReason, editHtml);
        Assert.Contains("Reviewer One", editHtml);
        Assert.Contains("Save changes", editHtml);
        Assert.Contains("Resubmit", editHtml);
    }

    [Fact]
    public async Task Edit_returns_404_for_other_users_returned_claim_and_for_non_editable_statuses()
    {
        var (owner, _, claimId, editPath) = await CreateSubmittedClaimAsync("ret_owner", "MP-8110", "Bo Park");
        var other = await factory.SignedInEmployeeAsync("ret_other", "MP-8111", "Cy Kim");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();

        // SubmittedToManager -> 404 for owner
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(editPath)).StatusCode);

        // Endorsed (AwaitingBenefits) -> 404 for owner
        await store.ReviewByManagerAsync(claimId, "endorse", "Aligned", "Dana Brooks");
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(editPath)).StatusCode);

        // ReturnedByBenefits -> 404 for another user (GET and POST)
        await store.ReviewByBenefitsAsync(claimId, "return", true, false, null, "Need clearer grade report", "HR Benefits");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(editPath)).StatusCode);
        var otherToken = AntiforgeryTokenIn(await other.GetStringAsync(NewClaimPath));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostWithTokenAsync(editPath, otherToken, CompleteFields())).StatusCode);

        // Resubmit and Approve -> 404 for owner
        await store.SubmitAsync(claimId, "Bo Park");
        await store.ReviewByAdminAsync(claimId, "approve", true, true, [1200m], "Approved", "HR Benefits");
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(editPath)).StatusCode);

        // Paid -> 404 for owner
        await store.RecordPaymentAsync(claimId, 1200m, new DateOnly(2027, 1, 10), "PAY-8110", "", "Payroll");
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(editPath)).StatusCode);

        // Denied claim -> 404 for owner
        var (deniedOwner, _, deniedId, deniedEditPath) = await CreateSubmittedClaimAsync("ret_denied", "MP-8112", "Di Cruz");
        await store.ReviewByManagerAsync(deniedId, "decline", "Not related to role", "Dana Brooks");
        Assert.Equal(HttpStatusCode.NotFound, (await deniedOwner.GetAsync(deniedEditPath)).StatusCode);
    }

    [Fact]
    public async Task Removing_and_replacing_attachments_works_on_returned_claims_and_is_refused_once_resubmitted()
    {
        var (client, _, claimId, editPath) = await CreateSubmittedClaimAsync("ret_docs", "MP-8120", "Eli Cho");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "return", "Receipt is blurry.", "Dana Brooks");

        var form = await client.GetStringAsync(editPath);
        var oldReceiptLink = DocumentLinks(form)["receipt.pdf"];
        var oldReceiptPath = (await store.GetDocumentAsync(claimId, (await store.GetClaimAsync(claimId))!.Documents.First(d => d.FileName == "receipt.pdf").Id))!.Value.Path;
        Assert.True(File.Exists(oldReceiptPath));

        // Remove old receipt
        var removeResponse = await client.PostClaimFormAsync(
            CompleteFields(), action: RemoveActionFor(form, "receipt.pdf"), formPath: editPath);
        Assert.Equal(HttpStatusCode.OK, removeResponse.StatusCode);
        var afterRemoveHtml = await removeResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("receipt.pdf", DocumentLinks(afterRemoveHtml).Keys);
        Assert.False(File.Exists(oldReceiptPath));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(oldReceiptLink)).StatusCode);

        // Upload replacement receipt and resubmit
        var resubmitResponse = await client.PostClaimFormAsync(
            CompleteFields(),
            action: "submit",
            formPath: editPath,
            files: [Pdf(ProofOfPaymentField, "itemized-receipt.pdf")]);
        var dashboard = await client.FollowAsync(resubmitResponse);

        Assert.Contains("resubmitted", dashboard);
        var updated = await store.GetClaimAsync(claimId);
        Assert.Equal(ClaimStatus.SubmittedToManager, updated!.Status);
        Assert.Equal(["grades.pdf", "itemized-receipt.pdf"], updated.Documents.Select(d => d.FileName).Order());

        // Cannot remove attachment once resubmitted
        var remainingDocId = updated.Documents.First().Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.RemoveDocumentAsync(claimId, remainingDocId, "Eli Cho"));
        var postRemoveAfterSubmit = await client.PostClaimFormAsync(
            CompleteFields(),
            AntiforgeryTokenIn(afterRemoveHtml),
            $"remove-document-{remainingDocId}",
            editPath);
        Assert.Equal(HttpStatusCode.NotFound, postRemoveAfterSubmit.StatusCode);
    }

    [Fact]
    public async Task Resubmitting_ReturnedByManager_claim_routes_back_to_manager_and_clears_ReturnReason()
    {
        var (client, reference, claimId, editPath) = await CreateSubmittedClaimAsync("ret_mgr_route", "MP-8130", "Fay Patel");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "return", "Explain project benefit.", "Dana Brooks");

        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(workPurpose: "Directly supports the Q2 database migration project."),
            action: "submit",
            formPath: editPath));

        Assert.Contains($"Claim {reference} resubmitted — awaiting manager review", WebUtility.HtmlDecode(dashboard));
        Assert.Null(EditLinkFor(dashboard, reference));

        var updated = await store.GetClaimAsync(claimId);
        Assert.Equal(ClaimStatus.SubmittedToManager, updated!.Status);
        Assert.Null(updated.ReturnReason);
        Assert.Equal("Manager review", updated.ActionNeeded);
    }

    [Fact]
    public async Task Resubmitting_ReturnedByBenefits_claim_returns_to_HR_Benefits_when_only_cost_grade_or_documents_change()
    {
        var (client, reference, claimId, editPath) = await CreateSubmittedClaimAsync("ret_ben_keep", "MP-8140", "Gus Nguyen");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "endorse", "Approved by manager", "Dana Brooks");
        await store.ReviewByBenefitsAsync(claimId, "return", false, true, null, "Correct tuition amount and attach itemized receipt.", "HR Benefits");

        // Replace document and update tuitionPaid (without changing course or work purpose)
        var form = await client.GetStringAsync(editPath);
        await client.PostClaimFormAsync(CompleteFields(), action: RemoveActionFor(form, "receipt.pdf"), formPath: editPath);

        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(tuitionPaid: "1100.00", grade: "A-"),
            action: "submit",
            formPath: editPath,
            files: [Pdf(ProofOfPaymentField, "clear-receipt.pdf")]));

        Assert.Contains($"Claim {reference} resubmitted — awaiting HR Benefits review", WebUtility.HtmlDecode(dashboard));

        var updated = await store.GetClaimAsync(claimId);
        Assert.Equal(ClaimStatus.AwaitingBenefits, updated!.Status);
        Assert.Equal("HR Benefits review", updated.ActionNeeded);
        Assert.Null(updated.ReturnReason);
        Assert.False(updated.PaymentEvidenceVerified);
        Assert.False(updated.CompletionEvidenceVerified);
    }

    [Theory]
    [InlineData("New work purpose for updated role.", "CIDM 4390", "Database Systems", "8151")]
    [InlineData("Supports my data analyst role.", "CIDM 4395", "Database Systems", "8152")]
    [InlineData("Supports my data analyst role.", "CIDM 4390", "Distributed Databases", "8153")]
    public async Task Resubmitting_ReturnedByBenefits_claim_reroutes_to_manager_when_course_or_work_purpose_changes(
        string newWorkPurpose, string newCourseCode, string newCourseName, string empNum)
    {
        var (client, reference, claimId, editPath) = await CreateSubmittedClaimAsync($"ret_ben_reroute_{empNum}", $"MP-{empNum}", "Hal Ortiz");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "endorse", "Aligned", "Dana Brooks");
        await store.ReviewByBenefitsAsync(claimId, "return", true, false, null, "Please verify course details.", "HR Benefits");

        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(workPurpose: newWorkPurpose, courseCode: newCourseCode, courseName: newCourseName),
            action: "submit",
            formPath: editPath));

        Assert.Contains($"Claim {reference} resubmitted — awaiting manager review", WebUtility.HtmlDecode(dashboard));

        var updated = await store.GetClaimAsync(claimId);
        Assert.Equal(ClaimStatus.SubmittedToManager, updated!.Status);
        Assert.Equal("Manager review", updated.ActionNeeded);
        Assert.False(updated.RequiresManagerReview);
    }

    [Fact]
    public async Task Saving_course_change_on_ReturnedByBenefits_claim_then_resubmitting_later_still_reroutes_to_manager()
    {
        var (client, reference, claimId, editPath) = await CreateSubmittedClaimAsync("ret_ben_save_then_submit", "MP-8160", "Ida Ross");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "endorse", "Aligned", "Dana Brooks");
        await store.ReviewByBenefitsAsync(claimId, "return", true, false, null, "Please clarify course.", "HR Benefits");

        // Save changes without resubmitting yet
        var saveDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(workPurpose: "Updated work purpose for cloud team."),
            action: "save",
            formPath: editPath));
        Assert.Contains($"Changes to claim {reference} saved.", saveDashboard);
        Assert.Equal(editPath, EditLinkFor(saveDashboard, reference));

        // Now reopen and resubmit without further edits
        var submitDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(workPurpose: "Updated work purpose for cloud team."),
            action: "submit",
            formPath: editPath));
        Assert.Contains($"Claim {reference} resubmitted — awaiting manager review", WebUtility.HtmlDecode(submitDashboard));

        var updated = await store.GetClaimAsync(claimId);
        Assert.Equal(ClaimStatus.SubmittedToManager, updated!.Status);
    }

    [Fact]
    public async Task Claim_history_records_each_return_and_resubmission_and_displays_on_User_Portal()
    {
        var (client, reference, claimId, editPath) = await CreateSubmittedClaimAsync("ret_history", "MP-8170", "Jay Vance");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();

        // 1. Manager returns
        await store.ReviewByManagerAsync(claimId, "return", "Need stronger justification.", "Dana Brooks");

        // 2. Employee edits & resubmits -> Manager review
        await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(workPurpose: "Needed for department SQL modernization."),
            action: "submit",
            formPath: editPath));

        // 3. Manager endorses -> HR Benefits
        await store.ReviewByManagerAsync(claimId, "endorse", "Justification clear.", "Dana Brooks");

        // 4. HR Benefits returns
        await store.ReviewByBenefitsAsync(claimId, "return", false, true, null, "Receipt must show zero balance.", "Pat HR");

        // 5. Employee replaces receipt & resubmits -> HR Benefits review
        var form = await client.GetStringAsync(editPath);
        await client.PostClaimFormAsync(
            CompleteFields(workPurpose: "Needed for department SQL modernization."),
            action: RemoveActionFor(form, "receipt.pdf"),
            formPath: editPath);
        await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(workPurpose: "Needed for department SQL modernization."),
            action: "submit",
            formPath: editPath,
            files: [Pdf(ProofOfPaymentField, "paid-receipt.pdf")]));

        var claim = await store.GetClaimAsync(claimId);
        Assert.NotNull(claim);

        var returns = claim.History.Where(e => e.Action == "Returned for correction").ToList();
        Assert.Equal(2, returns.Count);
        Assert.Equal(ClaimStatus.SubmittedToManager, returns[0].FromStatus);
        Assert.Equal(ClaimStatus.ReturnedByManager, returns[0].ToStatus);
        Assert.Equal("Need stronger justification.", returns[0].Reason);
        Assert.Equal(ClaimStatus.AwaitingBenefits, returns[1].FromStatus);
        Assert.Equal(ClaimStatus.ReturnedByBenefits, returns[1].ToStatus);
        Assert.Equal("Receipt must show zero balance.", returns[1].Reason);

        var resubmissions = claim.History.Where(e => e.Action == "Resubmitted claim").ToList();
        Assert.Equal(2, resubmissions.Count);
        Assert.Equal(ClaimStatus.ReturnedByManager, resubmissions[0].FromStatus);
        Assert.Equal(ClaimStatus.SubmittedToManager, resubmissions[0].ToStatus);
        Assert.Equal(ClaimStatus.ReturnedByBenefits, resubmissions[1].FromStatus);
        Assert.Equal(ClaimStatus.AwaitingBenefits, resubmissions[1].ToStatus);

        var dashboard = await client.GetStringAsync("/User");
        Assert.Contains(reference, dashboard);
        Assert.Contains("Returned for correction", dashboard);
        Assert.Contains("Resubmitted claim", dashboard);
        Assert.Contains("Need stronger justification.", dashboard);
        Assert.Contains("Receipt must show zero balance.", dashboard);
    }
}
