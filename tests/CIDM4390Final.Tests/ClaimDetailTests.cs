using System.Net;
using System.Text.RegularExpressions;
using CIDM4390Final.Domain;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;
using static CIDM4390Final.Tests.ClaimFormHelpers;

namespace CIDM4390Final.Tests;

public partial class ClaimDetailTests : IClassFixture<AppFactory>
{
    private const string DetailClaimPathPrefix = "/User/Claims/Detail/";
    private readonly AppFactory factory;

    public ClaimDetailTests(AppFactory factory)
    {
        this.factory = factory;
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));
    }

    private static Dictionary<string, string> CompleteFields(
        string workPurpose = "Supports my data analyst role.",
        string courseCode = "CIDM 4390",
        string courseName = "Database Systems",
        string tuitionPaid = "1200.00",
        string mandatoryFees = "75.00",
        string excludedCosts = "50.00",
        string discounts = "100.00",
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
        ["Input.Courses[0].MandatoryFees"] = mandatoryFees,
        ["Input.Courses[0].ExcludedCosts"] = excludedCosts,
        ["Input.Courses[0].ScholarshipsAndDiscounts"] = discounts,
    };

    private static Upload[] BothDocuments(string suffix = "") =>
    [
        Pdf(ProofOfPaymentField, $"receipt{suffix}.pdf"),
        Pdf(CompletionRecordField, $"grades{suffix}.pdf"),
    ];

    private async Task<(HttpClient Client, string Reference, string ClaimId)> CreateSubmittedClaimAsync(
        string username, string employeeId, string employeeName, string suffix = "")
    {
        var client = await factory.SignedInEmployeeAsync(username, employeeId, employeeName);
        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(), action: "submit", files: BothDocuments(suffix)));
        var reference = Assert.Single(HistoryReferences(dashboard));
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var claim = (await store.GetClaimsAsync()).Single(c => c.Reference == reference);
        return (client, reference, claim.Id);
    }

    private static string? DetailLinkFor(string dashboard, string reference)
    {
        var row = RowRegex().Matches(dashboard)
            .Select(match => match.Value)
            .Single(row => row.Contains($"<span class=\"font-monospace\">{reference}</span>"));
        var link = DetailLinkRegex().Match(row);
        return link.Success ? link.Groups[1].Value : null;
    }

    [GeneratedRegex("""<tr>.*?</tr>""", RegexOptions.Singleline)]
    private static partial Regex RowRegex();

    [GeneratedRegex("href=\"(" + DetailClaimPathPrefix + "[^\"]+)\"")]
    private static partial Regex DetailLinkRegex();

    [Fact]
    public async Task Submitted_approved_paid_and_denied_rows_link_to_Detail_while_draft_and_returned_link_to_Edit()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var client = await factory.SignedInEmployeeAsync("cd_all_links", "MP-9101", "Nora Diaz");

        // 1. Draft -> Edit link, no Detail link
        var (draftRef, draftEditPath) = await client.SaveDraftAsync(
            CompleteFields(courseCode: "CIDM 4391", courseName: "Draft Course"));

        // 2. SubmittedToManager -> Detail link, no Edit link
        var subDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(courseCode: "CIDM 4392", courseName: "Manager Review Course"), action: "submit", files: BothDocuments("_sub")));
        var subRef = HistoryReferences(subDashboard).Single(r => subDashboard.Contains("Manager Review Course") && r != draftRef);
        var subId = (await store.GetClaimsAsync()).Single(c => c.Reference == subRef).Id;

        // 3. ReturnedByManager -> Edit link, no Detail link
        var retDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(courseCode: "CIDM 4393", courseName: "Returned Course"), action: "submit", files: BothDocuments("_ret")));
        var retRef = HistoryReferences(retDashboard).Single(r => r != draftRef && r != subRef);
        var retId = (await store.GetClaimsAsync()).Single(c => c.Reference == retRef).Id;
        await store.ReviewByManagerAsync(retId, "return", "Please clarify purpose.", "Dana Brooks");

        // 4. ApprovedAwaitingPayment -> Detail link
        var appDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(courseCode: "CIDM 4394", courseName: "Approved Course"), action: "submit", files: BothDocuments("_app")));
        var appRef = HistoryReferences(appDashboard).Single(r => r != draftRef && r != subRef && r != retRef);
        var appId = (await store.GetClaimsAsync()).Single(c => c.Reference == appRef).Id;
        await store.ReviewByManagerAsync(appId, "endorse", "Aligned", "Dana Brooks");
        await store.ReviewByAdminAsync(appId, "approve", true, true, [1175m], "Approved", "HR Benefits");

        // 5. Paid -> Detail link
        var paidDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(courseCode: "CIDM 4395", courseName: "Paid Course"), action: "submit", files: BothDocuments("_paid")));
        var paidRef = HistoryReferences(paidDashboard).Single(r => r != draftRef && r != subRef && r != retRef && r != appRef);
        var paidId = (await store.GetClaimsAsync()).Single(c => c.Reference == paidRef).Id;
        await store.ReviewByManagerAsync(paidId, "endorse", "Aligned", "Dana Brooks");
        await store.ReviewByAdminAsync(paidId, "approve", true, true, [1175m], "Approved", "HR Benefits");
        await store.RecordPaymentAsync(paidId, 1175m, new DateOnly(2027, 1, 15), "PAY-9101", "", "Payroll");

        // 6. Denied -> Detail link
        var denDashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields(courseCode: "CIDM 4396", courseName: "Denied Course"), action: "submit", files: BothDocuments("_den")));
        var denRef = HistoryReferences(denDashboard).Single(r => r != draftRef && r != subRef && r != retRef && r != appRef && r != paidRef);
        var denId = (await store.GetClaimsAsync()).Single(c => c.Reference == denRef).Id;
        await store.ReviewByManagerAsync(denId, "decline", "Not job-related.", "Dana Brooks");

        var dashboard = await client.GetStringAsync("/User");

        // Editable claims -> Edit
        Assert.Equal(draftEditPath, EditLinkFor(dashboard, draftRef));
        Assert.Null(DetailLinkFor(dashboard, draftRef));
        Assert.Equal($"{EditClaimPathPrefix}{retId}", EditLinkFor(dashboard, retRef));
        Assert.Null(DetailLinkFor(dashboard, retRef));

        // Non-editable claims -> Detail
        Assert.Equal($"{DetailClaimPathPrefix}{subId}", DetailLinkFor(dashboard, subRef));
        Assert.Null(EditLinkFor(dashboard, subRef));
        Assert.Equal($"{DetailClaimPathPrefix}{appId}", DetailLinkFor(dashboard, appRef));
        Assert.Null(EditLinkFor(dashboard, appRef));
        Assert.Equal($"{DetailClaimPathPrefix}{paidId}", DetailLinkFor(dashboard, paidRef));
        Assert.Null(EditLinkFor(dashboard, paidRef));
        Assert.Equal($"{DetailClaimPathPrefix}{denId}", DetailLinkFor(dashboard, denRef));
        Assert.Null(EditLinkFor(dashboard, denRef));
    }

    [Fact]
    public async Task Detail_page_is_read_only_and_displays_courses_work_purpose_documents_status_payment_and_history()
    {
        var (client, reference, claimId) = await CreateSubmittedClaimAsync(
            "cd_read_only", "MP-9102", "Owen Cruz", "_ro");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();

        await store.ReviewByManagerAsync(claimId, "endorse", "Aligned with team goals.", "Dana Brooks");
        await store.ReviewByAdminAsync(claimId, "approve", true, true, [1175m], "Verified receipts.", "HR Benefits");
        await store.RecordPaymentAsync(claimId, 1175m, new DateOnly(2027, 1, 20), "PAY-9102", "", "Payroll");

        var response = await client.GetAsync($"{DetailClaimPathPrefix}{claimId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        // Status, reference, and basic details
        Assert.Contains(reference, html);
        Assert.Contains("Paid", html);
        Assert.Contains("West Texas A&amp;M University", html);
        Assert.Contains("Fall 2026", html);
        Assert.Contains("Supports my data analyst role.", html);

        // Courses
        Assert.Contains("Database Systems", html);
        Assert.Contains("CIDM 4390", html);
        Assert.Contains("$1,200.00", html);
        Assert.Contains("$1,175.00", html);

        // Documents & working downloads
        var docs = DocumentLinks(html);
        Assert.Equal(2, docs.Count);
        Assert.True(docs.ContainsKey("receipt_ro.pdf"));
        Assert.True(docs.ContainsKey("grades_ro.pdf"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(docs["receipt_ro.pdf"])).StatusCode);

        // Payment summary
        Assert.Contains("PAY-9102", html);
        Assert.Contains("Jan 20, 2027", html);

        // History
        Assert.Contains("Submitted claim", html);
        Assert.Contains("Endorsed educational purpose", html);
        Assert.Contains("Approved claim", html);
        Assert.Contains("Confirmed payment", html);

        // Read-only: no claim edit inputs, save/submit buttons, remove-document buttons, or admin review buttons
        Assert.DoesNotContain("Save draft", html);
        Assert.DoesNotContain("Resubmit", html);
        Assert.DoesNotContain("Approve Claim", html);
        Assert.DoesNotContain("remove-document-", html);
        Assert.DoesNotContain($"{EditClaimPathPrefix}{claimId}", html);
    }

    [Fact]
    public async Task Detail_page_for_denied_claim_shows_denial_reason()
    {
        var (client, reference, claimId) = await CreateSubmittedClaimAsync(
            "cd_denied", "MP-9103", "Priya Nair", "_den");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "decline", "Course is outside career track.", "Dana Brooks");

        var html = await client.GetStringAsync($"{DetailClaimPathPrefix}{claimId}");

        Assert.Contains(reference, html);
        Assert.Contains("Denied", html);
        Assert.Contains("Course is outside career track.", html);
        Assert.Contains("Dana Brooks", html);
    }

    [Fact]
    public async Task Direct_visit_to_Detail_for_editable_claim_shows_read_only_details_with_Edit_link()
    {
        var (client, reference, claimId) = await CreateSubmittedClaimAsync(
            "cd_editable_detail", "MP-9104", "Quinn Cole", "_ret");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        await store.ReviewByManagerAsync(claimId, "return", "Please upload itemized invoice.", "Dana Brooks");

        var response = await client.GetAsync($"{DetailClaimPathPrefix}{claimId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains(reference, html);
        Assert.Contains("Returned (Manager)", html);
        Assert.Contains("Please upload itemized invoice.", html);
        Assert.Contains($"{EditClaimPathPrefix}{claimId}", html);
    }

    [Fact]
    public async Task Employee_cannot_open_another_employees_claim_detail_or_unknown_id()
    {
        var (_, _, claimId) = await CreateSubmittedClaimAsync("cd_owner", "MP-9105", "Rey Ortiz", "_own");
        var other = await factory.SignedInEmployeeAsync("cd_intruder", "MP-9106", "Sam Park");

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{DetailClaimPathPrefix}{claimId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{DetailClaimPathPrefix}nonexistent-id")).StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_and_Admin_users_cannot_access_User_claim_detail()
    {
        var (_, _, claimId) = await CreateSubmittedClaimAsync("cd_auth_owner", "MP-9107", "Tia Gomez", "_auth");

        var anonymous = factory.CreateCookieClient();
        var anonResponse = await anonymous.GetAsync($"{DetailClaimPathPrefix}{claimId}");
        Assert.Equal(HttpStatusCode.Redirect, anonResponse.StatusCode);
        var anonLocation = anonResponse.Headers.Location!;
        Assert.StartsWith("/Account/Login", anonLocation.IsAbsoluteUri ? anonLocation.PathAndQuery : anonLocation.OriginalString);

        await factory.AddUserAsync("cd_admin", "cd-admin-password-1", Role.Admin);
        var admin = factory.CreateCookieClient();
        await admin.SignInAsync("cd_admin", "cd-admin-password-1");
        var adminResponse = await admin.GetAsync($"{DetailClaimPathPrefix}{claimId}");
        Assert.Equal(HttpStatusCode.Redirect, adminResponse.StatusCode);
        var adminLocation = adminResponse.Headers.Location!;
        Assert.StartsWith("/Account/AccessDenied", adminLocation.IsAbsoluteUri ? adminLocation.PathAndQuery : adminLocation.OriginalString);
    }

    [Fact]
    public async Task Standard_user_without_employee_record_sees_no_employee_record_on_Detail()
    {
        var (_, _, claimId) = await CreateSubmittedClaimAsync("cd_noemp_owner", "MP-9108", "Uma Bell", "_noemp");

        await factory.AddUserAsync("cd_noemp", "cd-noemp-password-1", Role.Standard);
        var noEmp = factory.CreateCookieClient();
        await noEmp.SignInAsync("cd_noemp", "cd-noemp-password-1");

        var response = await noEmp.GetAsync($"{DetailClaimPathPrefix}{claimId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Uma Bell", html);
        Assert.DoesNotContain("Database Systems", html);
    }
}
