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

    [Fact]
    public async Task Admin_Review_shows_TermUsed_and_AnnualUsed_alongside_TermAvailable_and_AnnualAvailable_and_lists_linked_prior_claims_excluding_current()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var allClaims = await store.GetClaimsAsync();
        var alexPending = allClaims.Single(c => c.Reference == "TR-1042");
        var alexSpring = allClaims.Single(c => c.Reference == "TR-1030");
        var alexSummer = allClaims.Single(c => c.Reference == "TR-1035");
        var alexPriorFall = allClaims.Single(c => c.Reference == "TR-1038");
        var jordanClaim = allClaims.Single(c => c.Reference == "TR-1041");

        await factory.AddUserAsync("adm_usage_view", "adm-password-1", Role.Admin);
        var adminClient = factory.CreateCookieClient();
        await adminClient.SignInAsync("adm_usage_view", "adm-password-1");

        var html = await adminClient.GetStringAsync($"/Admin/Review/{alexPending.Id}");

        // 1. TermUsed & AnnualUsed alongside TermAvailable & AnnualAvailable
        var estimateSection = AllowanceEstimateRegex().Match(html).Value;
        Assert.NotEmpty(estimateSection);
        var termCard = TermAllowanceRegex().Match(estimateSection).Value;
        Assert.Contains("Term Used", termCard);
        Assert.Contains("$1,200.00", termCard);
        Assert.Contains("Term Available", termCard);
        Assert.Contains("$2,800.00", termCard);

        var annualCard = AnnualAllowanceRegex().Match(estimateSection).Value;
        Assert.Contains("Annual Used", annualCard);
        Assert.Contains("$6,500.00", annualCard);
        Assert.Contains("Annual Available", annualCard);
        Assert.Contains("$1,500.00", annualCard);
        Assert.Contains("$1,500.00", estimateSection); // PotentialApproval

        // 2. Prior claims list for same term and benefit year, with status and amounts
        var priorSection = PriorClaimsRegex().Match(html).Value;
        Assert.NotEmpty(priorSection);

        Assert.Contains("TR-1038", priorSection);
        Assert.Contains("Same term", priorSection);
        Assert.Contains("TR-1035", priorSection);
        Assert.Contains("TR-1030", priorSection);
        Assert.Contains("Paid", priorSection);
        Assert.Contains("$1,200.00", priorSection);
        Assert.Contains("$2,300.00", priorSection);
        Assert.Contains("$3,000.00", priorSection);

        // 3. Each prior claim links to its detail view (and opens cleanly)
        foreach (var prior in new[] { alexPriorFall, alexSummer, alexSpring })
        {
            Assert.Contains($"/Admin/Review/{prior.Id}", priorSection);
            var priorResponse = await adminClient.GetAsync($"/Admin/Review/{prior.Id}");
            Assert.Equal(HttpStatusCode.OK, priorResponse.StatusCode);
            var priorHtml = await priorResponse.Content.ReadAsStringAsync();
            Assert.Contains(prior.Reference, priorHtml);
            Assert.DoesNotContain($"/Admin/Review/{prior.Id}", PriorClaimsRegex().Match(priorHtml).Value);
        }

        // 4. Excludes the claim currently under review (and other employees)
        Assert.DoesNotContain(alexPending.Reference, priorSection);
        Assert.DoesNotContain($"/Admin/Review/{alexPending.Id}", priorSection);
        Assert.DoesNotContain(jordanClaim.Reference, priorSection);

        // Empty state for employee with no prior claims in same term/benefit year also excludes current claim
        var jordanHtml = await adminClient.GetStringAsync($"/Admin/Review/{jordanClaim.Id}");
        var jordanPriorSection = PriorClaimsRegex().Match(jordanHtml).Value;
        Assert.Contains("No prior claims for this employee in the same term or benefit year.", jordanPriorSection);
        Assert.DoesNotContain(jordanClaim.Reference, jordanPriorSection);
    }

    [Fact]
    public async Task Admin_Review_prior_claims_scopes_to_same_term_and_benefit_year_and_includes_pending_and_approved_claims()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        const string employeeId = "MP-7799";
        const string employeeName = "Casey Mercer";

        // Prior benefit year (2025): Paid $2,500 -> must NOT appear for 2026 review or count in 2026 AnnualUsed
        var priorYearDraft = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = employeeId,
            EmployeeName = employeeName,
            HireDate = new DateOnly(2020, 1, 1),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "State Tech",
            AcademicTerm = "Fall 2025",
            TermStart = new DateOnly(2025, 8, 25),
            TermEnd = new DateOnly(2025, 12, 12),
            WorkPurpose = "Prior year coursework",
            Courses = [new CourseCharge { CourseCode = "CS-101", Title = "Foundations", TuitionPaid = 2500m, Grade = "A" }]
        }, employeeName);
        await using (var pay = new MemoryStream("pay"u8.ToArray()))
            await store.AddEvidenceAsync(priorYearDraft.Id, ClaimDocument.ProofOfPayment, "pay25.pdf", pay, pay.Length, employeeName);
        await using (var comp = new MemoryStream("comp"u8.ToArray()))
            await store.AddEvidenceAsync(priorYearDraft.Id, ClaimDocument.CompletionRecord, "comp25.pdf", comp, comp.Length, employeeName);
        var previousClock = factory.Clock.GetUtcNow();
        try
        {
            factory.Clock.SetUtcNow(new DateTimeOffset(2025, 12, 20, 12, 0, 0, TimeSpan.Zero));
            await store.SubmitAsync(priorYearDraft.Id, employeeName);
            await store.ReviewByManagerAsync(priorYearDraft.Id, "endorse", "OK", "Dana Brooks");
            await store.ReviewByAdminAsync(priorYearDraft.Id, "approve", true, true, [2500m], "OK", "HR Benefits");
            await store.RecordPaymentAsync(priorYearDraft.Id, 2500m, new DateOnly(2026, 1, 10), "PAY-7799-25", "", "Payroll");

            // Same benefit year (2026), earlier term (Spring 2026): ApprovedAwaitingPayment $1,400 -> included & counted in AnnualUsed
            var springDraft = await store.SaveDraftAsync(new TuitionClaim
            {
                EmployeeId = employeeId,
                EmployeeName = employeeName,
                HireDate = new DateOnly(2020, 1, 1),
                EmployeeIsActive = true,
                EmployeeIsFullTime = true,
                School = "State Tech",
                AcademicTerm = "Spring 2026",
                TermStart = new DateOnly(2026, 1, 12),
                TermEnd = new DateOnly(2026, 5, 15),
                WorkPurpose = "Spring coursework",
                Courses = [new CourseCharge { CourseCode = "CS-201", Title = "Data Structures", TuitionPaid = 1400m, Grade = "A" }]
            }, employeeName);
            await using (var pay = new MemoryStream("pay"u8.ToArray()))
                await store.AddEvidenceAsync(springDraft.Id, ClaimDocument.ProofOfPayment, "pay26s.pdf", pay, pay.Length, employeeName);
            await using (var comp = new MemoryStream("comp"u8.ToArray()))
                await store.AddEvidenceAsync(springDraft.Id, ClaimDocument.CompletionRecord, "comp26s.pdf", comp, comp.Length, employeeName);
            factory.Clock.SetUtcNow(new DateTimeOffset(2026, 5, 20, 12, 0, 0, TimeSpan.Zero));
            await store.SubmitAsync(springDraft.Id, employeeName);
            await store.ReviewByManagerAsync(springDraft.Id, "endorse", "OK", "Dana Brooks");
            await store.ReviewByAdminAsync(springDraft.Id, "approve", true, true, [1400m], "OK", "HR Benefits");

            // Same term (Fall 2026), overlapping pending claim ($900) -> included for overlap visibility, 0 used
            factory.Clock.SetUtcNow(new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));
            var overlapDraft = await store.SaveDraftAsync(new TuitionClaim
            {
                EmployeeId = employeeId,
                EmployeeName = employeeName,
                HireDate = new DateOnly(2020, 1, 1),
                EmployeeIsActive = true,
                EmployeeIsFullTime = true,
                School = "State Tech",
                AcademicTerm = "Fall 2026",
                TermStart = new DateOnly(2026, 8, 24),
                TermEnd = new DateOnly(2026, 12, 11),
                WorkPurpose = "Parallel Fall course",
                Courses = [new CourseCharge { CourseCode = "CS-310", Title = "Distributed Systems", TuitionPaid = 900m, Grade = "B+" }]
            }, employeeName);
            await using (var pay = new MemoryStream("pay"u8.ToArray()))
                await store.AddEvidenceAsync(overlapDraft.Id, ClaimDocument.ProofOfPayment, "pay26f1.pdf", pay, pay.Length, employeeName);
            await using (var comp = new MemoryStream("comp"u8.ToArray()))
                await store.AddEvidenceAsync(overlapDraft.Id, ClaimDocument.CompletionRecord, "comp26f1.pdf", comp, comp.Length, employeeName);
            var overlapClaim = await store.SubmitAsync(overlapDraft.Id, employeeName);

            // Same term (Fall 2026) unsubmitted Draft -> must NOT appear on reviewer screen
            var unsubmittedDraft = await store.SaveDraftAsync(new TuitionClaim
            {
                EmployeeId = employeeId,
                EmployeeName = employeeName,
                HireDate = new DateOnly(2020, 1, 1),
                EmployeeIsActive = true,
                EmployeeIsFullTime = true,
                School = "State Tech",
                AcademicTerm = "Fall 2026",
                TermStart = new DateOnly(2026, 8, 24),
                TermEnd = new DateOnly(2026, 12, 11),
                WorkPurpose = "Draft course",
                Courses = [new CourseCharge { CourseCode = "CS-399", Title = "Draft Seminar", TuitionPaid = 400m, Grade = "A" }]
            }, employeeName);

            // Claim under review in Fall 2026 ($1,100)
            var currentDraft = await store.SaveDraftAsync(new TuitionClaim
            {
                EmployeeId = employeeId,
                EmployeeName = employeeName,
                HireDate = new DateOnly(2020, 1, 1),
                EmployeeIsActive = true,
                EmployeeIsFullTime = true,
                School = "State Tech",
                AcademicTerm = "Fall 2026",
                TermStart = new DateOnly(2026, 8, 24),
                TermEnd = new DateOnly(2026, 12, 11),
                WorkPurpose = "Primary Fall course",
                Courses = [new CourseCharge { CourseCode = "CS-410", Title = "Cloud Architecture", TuitionPaid = 1100m, Grade = "A" }]
            }, employeeName);
            await using (var pay = new MemoryStream("pay"u8.ToArray()))
                await store.AddEvidenceAsync(currentDraft.Id, ClaimDocument.ProofOfPayment, "pay26f2.pdf", pay, pay.Length, employeeName);
            await using (var comp = new MemoryStream("comp"u8.ToArray()))
                await store.AddEvidenceAsync(currentDraft.Id, ClaimDocument.CompletionRecord, "comp26f2.pdf", comp, comp.Length, employeeName);
            var currentClaim = await store.SubmitAsync(currentDraft.Id, employeeName);

            await factory.AddUserAsync("adm_scope_test", "adm-password-1", Role.Admin);
            var adminClient = factory.CreateCookieClient();
            await adminClient.SignInAsync("adm_scope_test", "adm-password-1");

            var html = await adminClient.GetStringAsync($"/Admin/Review/{currentClaim.Id}");

            var estimateSection = AllowanceEstimateRegex().Match(html).Value;
            Assert.Contains("$0.00", TermAllowanceRegex().Match(estimateSection).Value);
            Assert.Contains("$4,000.00", TermAllowanceRegex().Match(estimateSection).Value);
            Assert.Contains("$1,400.00", AnnualAllowanceRegex().Match(estimateSection).Value);
            Assert.Contains("$6,600.00", AnnualAllowanceRegex().Match(estimateSection).Value);

            var priorSection = PriorClaimsRegex().Match(html).Value;
            Assert.Contains(springDraft.Reference, priorSection);
            Assert.Contains("Approved", priorSection);
            Assert.Contains("$1,400.00", priorSection);
            Assert.Contains(overlapClaim.Reference, priorSection);
            Assert.Contains("Manager Review", priorSection);
            Assert.Contains("$900.00", priorSection);
            Assert.Contains($"/Admin/Review/{springDraft.Id}", priorSection);
            Assert.Contains($"/Admin/Review/{overlapClaim.Id}", priorSection);

            Assert.DoesNotContain(currentClaim.Reference, priorSection);
            Assert.DoesNotContain(priorYearDraft.Reference, priorSection);
            Assert.DoesNotContain(unsubmittedDraft.Reference, priorSection);
        }
        finally
        {
            factory.Clock.SetUtcNow(previousClock);
        }
    }

    [GeneratedRegex("""name="__RequestVerificationToken" type="hidden" value="([^"]+)" """)]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("""<section[^>]*data-allowance-estimate.*?</section>""", RegexOptions.Singleline)]
    private static partial Regex AllowanceEstimateRegex();

    [GeneratedRegex("""data-term-allowance.*?(?=data-annual-allowance)""", RegexOptions.Singleline)]
    private static partial Regex TermAllowanceRegex();

    [GeneratedRegex("""data-annual-allowance.*?</section>""", RegexOptions.Singleline)]
    private static partial Regex AnnualAllowanceRegex();

    [GeneratedRegex("""<section[^>]*data-prior-claims.*?</section>""", RegexOptions.Singleline)]
    private static partial Regex PriorClaimsRegex();
}
