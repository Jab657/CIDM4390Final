using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CIDM4390Final.Domain;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public sealed class IsolatedClaimsAppFactory : AppFactory
{
    private readonly string _claimsDirectory =
        Path.Combine(Path.GetTempPath(), $"cidm4390-claims-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        Directory.CreateDirectory(_claimsDirectory);
        builder.UseSetting("TuitionClaims:DataDirectory", _claimsDirectory);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_claimsDirectory))
        {
            Directory.Delete(_claimsDirectory, recursive: true);
        }
    }
}

public partial class AdminReviewIntegrationTests(IsolatedClaimsAppFactory factory) : IClassFixture<IsolatedClaimsAppFactory>
{
    [Fact]
    public async Task Only_Admins_can_open_Admin_Review_or_download_claim_attachments()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var targetClaim = (await store.GetClaimsAsync()).First(c => c.IsAwaitingReview);

        // Unauthenticated -> Login
        var anonClient = factory.CreateCookieClient();
        var anonResponse = await anonClient.GetAsync($"/Admin/Review/{targetClaim.Id}");
        Assert.Equal(HttpStatusCode.Redirect, anonResponse.StatusCode);
        Assert.Equal("/Account/Login", anonResponse.Headers.Location?.AbsolutePath);

        // Standard user -> AccessDenied -> User Portal
        await factory.AddUserAsync("std_review_block", "std-password-1", Role.Standard, "MP-1002", "Alex Vega");
        var stdClient = factory.CreateCookieClient();
        await stdClient.SignInAsync("std_review_block", "std-password-1");

        var stdGet = await stdClient.GetFollowingRedirectsAsync($"/Admin/Review/{targetClaim.Id}");
        Assert.Equal("/User", stdGet.FinalPath);
        Assert.Contains(">Access denied.<", stdGet.FinalBody);

        // Standard user cannot POST an approval/denial either (even with a valid antiforgery token from /User)
        var userHtml = await stdClient.GetStringAsync("/User");
        var token = AntiforgeryToken().Match(userHtml).Groups[1].Value;
        var stdPost = await stdClient.PostAsync($"/Admin/Review/{targetClaim.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Action"] = "approve"
        }));
        Assert.Equal(HttpStatusCode.Redirect, stdPost.StatusCode);
        Assert.Equal("/Account/AccessDenied", stdPost.Headers.Location?.AbsolutePath);

        var reloadedClaim = await store.GetClaimAsync(targetClaim.Id);
        Assert.Equal(targetClaim.Status, reloadedClaim!.Status);
    }

    [Fact]
    public async Task Admin_can_view_awaiting_review_list_open_details_download_attachment_approve_and_see_in_employee_portal()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var draft = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-7701",
            EmployeeName = "Jamie Brooks",
            Department = "Finance",
            ManagerName = "Dana Brooks",
            HireDate = today.AddYears(-1),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "Midwest College",
            AcademicTerm = "Fall 2026",
            TermStart = today.AddDays(-100),
            TermEnd = today.AddDays(-5),
            WorkPurpose = "Financial modeling certification",
            Courses = [new CourseCharge { CourseCode = "FIN-310", Title = "Corporate Finance", TuitionPaid = 1200m, Grade = "A" }]
        }, "Jamie Brooks");

        await using (var pay = new MemoryStream(Encoding.UTF8.GetBytes("receipt-bytes")))
        {
            await store.AddEvidenceAsync(draft.Id, "Payment", "tuition-receipt.pdf", pay, pay.Length, "Jamie Brooks");
        }
        await using (var grade = new MemoryStream(Encoding.UTF8.GetBytes("grade-bytes")))
        {
            await store.AddEvidenceAsync(draft.Id, "Completion", "grade-report.png", grade, grade.Length, "Jamie Brooks");
        }
        var submitted = await store.SubmitAsync(draft.Id, "Jamie Brooks");

        await factory.AddUserAsync("adm_reviewer", "adm-password-1", Role.Admin);
        var adminClient = factory.CreateCookieClient();
        await adminClient.SignInAsync("adm_reviewer", "adm-password-1");

        // Admin Portal shows Awaiting Review + All Claims History
        var adminHtml = await adminClient.GetStringAsync("/Admin");
        Assert.Contains("Submitted Claims Awaiting Review", adminHtml);
        Assert.Contains("All Claims History", adminHtml);
        Assert.Contains(submitted.Reference, adminHtml);

        // Open claim review page
        var reviewHtml = await adminClient.GetStringAsync($"/Admin/Review/{submitted.Id}");
        Assert.Contains(submitted.Reference, reviewHtml);
        Assert.Contains("Corporate Finance", reviewHtml);
        Assert.Contains("Excluded Costs", reviewHtml);
        Assert.Contains("tuition-receipt.pdf", reviewHtml);
        Assert.Contains("Claim History", reviewHtml);

        // Download uploaded attachment
        var docId = submitted.Documents.First(d => d.FileName == "tuition-receipt.pdf").Id;
        var docResponse = await adminClient.GetAsync($"/Admin/Review/{submitted.Id}?handler=Document&documentId={docId}");
        Assert.Equal(HttpStatusCode.OK, docResponse.StatusCode);
        Assert.Equal("application/pdf", docResponse.Content.Headers.ContentType?.MediaType);

        // Approve claim
        var token = AntiforgeryToken().Match(reviewHtml).Groups[1].Value;
        var postResponse = await adminClient.PostAsync($"/Admin/Review/{submitted.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Action"] = "approve",
            ["PaymentEvidenceVerified"] = "true",
            ["CompletionEvidenceVerified"] = "true",
            ["VerifiedCosts[0]"] = "1200.00",
            ["Reason"] = "All documentation verified"
        }));
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);

        // Review page reflects Approved status and history entry
        var updatedReviewHtml = await adminClient.GetStringAsync($"/Admin/Review/{submitted.Id}");
        Assert.Contains("Approved", updatedReviewHtml);
        Assert.Contains("adm_reviewer", updatedReviewHtml);
        Assert.Contains("All documentation verified", updatedReviewHtml);

        // Employee sees updated status and history in User Portal
        await factory.AddUserAsync("emp_jamie", "jamie-password-1", Role.Standard, "MP-7701", "Jamie Brooks");
        var empClient = factory.CreateCookieClient();
        await empClient.SignInAsync("emp_jamie", "jamie-password-1");

        var userHtml = await empClient.GetStringAsync("/User");
        Assert.Contains(submitted.Reference, userHtml);
        Assert.Contains("Approved", userHtml);
        Assert.Contains("All documentation verified", userHtml);
        Assert.Contains("adm_reviewer", userHtml);
    }

    [Fact]
    public async Task Admin_denying_a_claim_requires_a_reason_and_persists_denial_to_history_and_employee_portal()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var targetClaim = (await store.GetClaimsAsync()).First(c => c.Reference == "TR-1043");

        await factory.AddUserAsync("adm_denier", "adm-password-1", Role.Admin);
        var adminClient = factory.CreateCookieClient();
        await adminClient.SignInAsync("adm_denier", "adm-password-1");

        var reviewHtml = await adminClient.GetStringAsync($"/Admin/Review/{targetClaim.Id}");
        var token = AntiforgeryToken().Match(reviewHtml).Groups[1].Value;

        // Missing reason -> 200 Page with error
        var emptyDeny = await adminClient.PostAsync($"/Admin/Review/{targetClaim.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Action"] = "deny",
            ["Reason"] = ""
        }));
        Assert.Equal(HttpStatusCode.OK, emptyDeny.StatusCode);
        var errorHtml = await emptyDeny.Content.ReadAsStringAsync();
        Assert.Contains("A denial reason is required.", errorHtml);

        // With reason -> Redirects & Denied
        token = AntiforgeryToken().Match(errorHtml).Groups[1].Value;
        var validDeny = await adminClient.PostAsync($"/Admin/Review/{targetClaim.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Action"] = "deny",
            ["Reason"] = "Receipt does not show proof of payment."
        }));
        Assert.Equal(HttpStatusCode.Redirect, validDeny.StatusCode);

        var updatedReview = await adminClient.GetStringAsync($"/Admin/Review/{targetClaim.Id}");
        Assert.Contains("Denied", updatedReview);
        Assert.Contains("Receipt does not show proof of payment.", updatedReview);
        Assert.Contains("adm_denier", updatedReview);

        // Employee sees Denied status and reason in User Portal
        await factory.AddUserAsync("emp_morgan_test", "morgan-password-1", Role.Standard, "MP-1003", "Morgan Shaw");
        var empClient = factory.CreateCookieClient();
        await empClient.SignInAsync("emp_morgan_test", "morgan-password-1");

        var empHtml = await empClient.GetStringAsync("/User");
        Assert.Contains("TR-1043", empHtml);
        Assert.Contains("Denied", empHtml);
        Assert.Contains("Receipt does not show proof of payment.", empHtml);
    }

    [Theory]
    [InlineData("C", true)]
    [InlineData("Pass", true)]
    [InlineData("C-", false)]
    [InlineData("Fail", false)]
    public async Task Claim_submitted_through_form_shows_grade_and_excluded_costs_on_review_and_only_qualifying_grades_can_be_approved(
        string grade, bool qualifies)
    {
        var client = await factory.SignedInEmployeeAsync($"emp_grade_{grade.Replace("-", "minus")}", $"MP-88{grade.Length}{(qualifies ? 1 : 0)}", "Pat Lee");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fields = new Dictionary<string, string>
        {
            ["Input.Institution"] = "State University",
            ["Input.TermName"] = "Fall 2026",
            ["Input.TermStart"] = today.AddDays(-90).ToString("yyyy-MM-dd"),
            ["Input.TermEnd"] = today.AddDays(-5).ToString("yyyy-MM-dd"),
            ["Input.WorkPurpose"] = "Directly supports team analytics.",
            ["Input.Courses[0].CourseCode"] = "CS-310",
            ["Input.Courses[0].CourseName"] = "Applied Analytics",
            ["Input.Courses[0].Grade"] = grade,
            ["Input.Courses[0].TuitionPaid"] = "1000.00",
            ["Input.Courses[0].MandatoryFees"] = "100.00",
            ["Input.Courses[0].ExcludedCosts"] = "150.00",
            ["Input.Courses[0].ScholarshipsAndDiscounts"] = "50.00",
        };
        var files = new[]
        {
            ClaimFormHelpers.Pdf(ClaimFormHelpers.ProofOfPaymentField, "receipt.pdf"),
            ClaimFormHelpers.Pdf(ClaimFormHelpers.CompletionRecordField, "grades.pdf"),
        };

        var submitResponse = await client.PostClaimFormAsync(fields, action: "submit", files: files);
        var dashboard = await client.FollowAsync(submitResponse);
        var reference = Assert.Single(ClaimFormHelpers.HistoryReferences(dashboard));

        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var submitted = (await store.GetClaimsAsync()).Single(c => c.Reference == reference);

        Assert.Equal(1200.00m, submitted.RequestedAmount);
        Assert.Equal(qualifies ? 1050.00m : 0m, submitted.EligibleAmount);

        var adminUsername = $"adm_grade_{grade.Replace("-", "minus")}";
        await factory.AddUserAsync(adminUsername, "adm-password-1", Role.Admin);
        var adminClient = factory.CreateCookieClient();
        await adminClient.SignInAsync(adminUsername, "adm-password-1");

        var reviewHtml = await adminClient.GetStringAsync($"/Admin/Review/{submitted.Id}");
        Assert.Contains("Excluded Costs", reviewHtml);
        Assert.Contains("$150.00", reviewHtml);
        Assert.Contains($">{grade}<", Regex.Replace(reviewHtml, @"\s+", " ").Replace("> ", ">").Replace(" <", "<"));

        var token = AntiforgeryToken().Match(reviewHtml).Groups[1].Value;
        var approveResponse = await adminClient.PostAsync($"/Admin/Review/{submitted.Id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Action"] = "approve",
            ["PaymentEvidenceVerified"] = "true",
            ["CompletionEvidenceVerified"] = "true",
            ["VerifiedCosts[0]"] = qualifies ? "1050.00" : "0.00",
        }));

        if (qualifies)
        {
            Assert.Equal(HttpStatusCode.Redirect, approveResponse.StatusCode);
            var approvedReview = await adminClient.GetStringAsync($"/Admin/Review/{submitted.Id}");
            Assert.Contains("Approved", approvedReview);
            Assert.Contains("$1,050.00", approvedReview);
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);
            var errorHtml = await approveResponse.Content.ReadAsStringAsync();
            Assert.Contains("This claim has $0.00 in eligible costs and cannot be approved.", errorHtml);
        }
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();
}
