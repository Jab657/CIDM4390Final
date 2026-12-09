using System.Net;
using System.Text.RegularExpressions;
using CIDM4390Final.Domain;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;
using static CIDM4390Final.Tests.ClaimFormHelpers;

namespace CIDM4390Final.Tests;

public partial class AllowanceSummaryTests : IClassFixture<IsolatedClaimsAppFactory>
{
    private readonly IsolatedClaimsAppFactory factory;

    public AllowanceSummaryTests(IsolatedClaimsAppFactory factory)
    {
        this.factory = factory;
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));
    }

    private static string AllowanceSection(string html) =>
        AllowanceSectionRegex().Match(html).Value;

    private static string TermCard(string html) =>
        TermCardRegex().Match(html).Value;

    private static string AnnualCard(string html) =>
        AnnualCardRegex().Match(html).Value;

    [GeneratedRegex("""<section[^>]*data-allowance-summary.*?</section>""", RegexOptions.Singleline)]
    private static partial Regex AllowanceSectionRegex();

    [GeneratedRegex("""data-term-allowance.*?(?=data-annual-allowance)""", RegexOptions.Singleline)]
    private static partial Regex TermCardRegex();

    [GeneratedRegex("""data-annual-allowance.*?</section>""", RegexOptions.Singleline)]
    private static partial Regex AnnualCardRegex();

    private static Dictionary<string, string> ClaimFields(
        string termName,
        string termStart,
        string termEnd,
        string tuitionPaid,
        string courseCode = "CS-410",
        string courseName = "Software Architecture") => new()
    {
        ["Input.Institution"] = "West Texas A&M University",
        ["Input.TermName"] = termName,
        ["Input.TermStart"] = termStart,
        ["Input.TermEnd"] = termEnd,
        ["Input.WorkPurpose"] = "Supports role responsibilities.",
        ["Input.Courses[0].CourseCode"] = courseCode,
        ["Input.Courses[0].CourseName"] = courseName,
        ["Input.Courses[0].Grade"] = "A",
        ["Input.Courses[0].TuitionPaid"] = tuitionPaid,
    };

    private static Upload[] BothDocuments(string suffix = "") =>
    [
        Pdf(ProofOfPaymentField, $"receipt{suffix}.pdf"),
        Pdf(CompletionRecordField, $"grades{suffix}.pdf"),
    ];

    [Fact]
    public async Task Employee_with_no_claims_sees_full_term_and_calendar_year_allowances_labeled()
    {
        var client = await factory.SignedInEmployeeAsync("allow_none", "MP-9501", "Casey Lin");

        var dashboard = await client.GetStringAsync("/User");
        var section = AllowanceSection(dashboard);

        Assert.NotEmpty(section);
        Assert.Contains("Spring 2027", section);
        Assert.Contains("2027", section);
        Assert.Contains("$4,000.00", section);
        Assert.Contains("$8,000.00", section);
        Assert.Contains("Remaining Term Allowance", section);
        Assert.Contains("Remaining Calendar-Year Allowance", section);

        var newForm = await client.GetStringAsync(NewClaimPath);
        var formSection = AllowanceSection(newForm);
        Assert.Contains("$4,000.00", formSection);
        Assert.Contains("$8,000.00", formSection);
        Assert.Contains("Spring 2027", formSection);
    }

    [Fact]
    public async Task Allowance_summary_accounts_for_prior_approved_and_paid_claims_for_sample_employee()
    {
        await factory.AddUserAsync("allow_alex", "allow-alex-password-1", Role.Standard, "MP-1002", "Alex Vega");
        var client = factory.CreateCookieClient();
        await client.SignInAsync("allow_alex", "allow-alex-password-1");

        // Sample data for MP-1002:
        // Spring 2026 Paid $3,000, Summer 2026 Paid $2,300, Fall 2026 Paid $1,200, Fall 2026 AwaitingBenefits $4,500
        var dashboard = await client.GetStringAsync("/User");
        var section = AllowanceSection(dashboard);

        Assert.Contains("Fall 2026", section);
        Assert.Contains("2026", section);

        var termCard = TermCard(section);
        Assert.Contains("$2,800.00", termCard);
        Assert.Contains("of $4,000.00", termCard);
        Assert.Contains("$1,200.00 used", termCard);

        var annualCard = AnnualCard(section);
        Assert.Contains("$1,500.00", annualCard);
        Assert.Contains("of $8,000.00", annualCard);
        Assert.Contains("$6,500.00 used", annualCard);

        Assert.Contains("capped by your remaining 2026 calendar-year allowance", section);

        // Filtering table rows does not alter the allowance summary
        var filteredDashboard = await client.GetStringAsync("/User?Status=Draft");
        var filteredSection = AllowanceSection(filteredDashboard);
        Assert.Contains("$2,800.00", TermCard(filteredSection));
        Assert.Contains("$1,500.00", AnnualCard(filteredSection));
    }

    [Fact]
    public async Task Allowance_summary_updates_after_claim_is_approved_paid_or_denied_and_ignores_drafts()
    {
        var client = await factory.SignedInEmployeeAsync("allow_lifecycle", "MP-9502", "Devon Shaw");
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();

        // Create a Draft in Fall 2026 ($900) - must not reduce remaining allowance
        await client.SaveDraftAsync(ClaimFields("Fall 2026", "2026-08-24", "2026-12-11", "900.00", "CS-101", "Draft Course"));

        // Submit Claim 1 in Fall 2026 ($1,800)
        await client.FollowAsync(await client.PostClaimFormAsync(
            ClaimFields("Fall 2026", "2026-08-24", "2026-12-11", "1800.00", "CS-201", "Systems Design"),
            action: "submit",
            files: BothDocuments("_1")));
        var claim1 = (await store.GetClaimsAsync()).Single(c => c.EmployeeId == "MP-9502" && c.Status == ClaimStatus.SubmittedToManager);

        // While Pending: full $4,000 and $8,000 remain, with $1,800 pending review noted
        var pendingHtml = AllowanceSection(await client.GetStringAsync("/User"));
        Assert.Contains("Fall 2026", pendingHtml);
        Assert.Contains("2026", pendingHtml);
        Assert.Contains("$4,000.00", TermCard(pendingHtml));
        Assert.Contains("$8,000.00", AnnualCard(pendingHtml));
        Assert.Contains("$1,800.00 pending review", TermCard(pendingHtml));

        // Approve Claim 1 ($1,800) -> remaining drops to $2,200 term / $6,200 annual
        await store.ReviewByManagerAsync(claim1.Id, "endorse", "Approved by manager", "Dana Brooks");
        await store.ReviewByAdminAsync(claim1.Id, "approve", true, true, [1800m], "Verified", "HR Benefits");

        var approvedHtml = AllowanceSection(await client.GetStringAsync("/User"));
        Assert.Contains("$2,200.00", TermCard(approvedHtml));
        Assert.Contains("$1,800.00 used", TermCard(approvedHtml));
        Assert.Contains("$6,200.00", AnnualCard(approvedHtml));
        Assert.Contains("$1,800.00 used", AnnualCard(approvedHtml));

        // Record Payment on Claim 1 ($1,800) -> remaining stays $2,200 term / $6,200 annual and shows paid
        await store.RecordPaymentAsync(claim1.Id, 1800m, new DateOnly(2027, 1, 10), "PAY-9502", "", "Payroll");

        var paidHtml = AllowanceSection(await client.GetStringAsync("/User"));
        Assert.Contains("$2,200.00", TermCard(paidHtml));
        Assert.Contains("$1,800.00 paid", TermCard(paidHtml));
        Assert.Contains("$6,200.00", AnnualCard(paidHtml));
        Assert.Contains("$1,800.00 paid", AnnualCard(paidHtml));

        // Submit Claim 2 in same Fall 2026 term ($1,000)
        await client.FollowAsync(await client.PostClaimFormAsync(
            ClaimFields("Fall 2026", "2026-08-24", "2026-12-11", "1000.00", "CS-301", "Cloud Security"),
            action: "submit",
            files: BothDocuments("_2")));
        var claim2 = (await store.GetClaimsAsync()).Single(c => c.EmployeeId == "MP-9502" && c.Status == ClaimStatus.SubmittedToManager);

        var pending2Html = AllowanceSection(await client.GetStringAsync("/User"));
        Assert.Contains("$1,000.00 pending review", TermCard(pending2Html));
        Assert.Contains("$2,200.00", TermCard(pending2Html));

        // Deny Claim 2 -> pending drops off and remaining stays $2,200 term / $6,200 annual
        await store.ReviewByManagerAsync(claim2.Id, "decline", "Not aligned with role", "Dana Brooks");

        var deniedHtml = AllowanceSection(await client.GetStringAsync("/User"));
        Assert.Contains("$2,200.00", TermCard(deniedHtml));
        Assert.Contains("$6,200.00", AnnualCard(deniedHtml));
        Assert.DoesNotContain("pending review", deniedHtml);

        // Claim Detail page also displays the Allowance Summary for that claim's term and year
        var detailHtml = AllowanceSection(await client.GetStringAsync($"/User/Claims/Detail/{claim1.Id}"));
        Assert.Contains("Fall 2026", detailHtml);
        Assert.Contains("2026", detailHtml);
        Assert.Contains("$2,200.00", TermCard(detailHtml));
        Assert.Contains("$6,200.00", AnnualCard(detailHtml));
    }

    [Fact]
    public async Task Allowance_summary_scopes_to_benefit_year_by_term_end_and_allows_switching_terms()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var client = await factory.SignedInEmployeeAsync("allow_multi", "MP-9503", "Robin Lane");

        // Prior year claim: Fall 2025 ($2,500 Paid) - must not count toward 2026 calendar-year allowance
        var fall2025 = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-9503",
            EmployeeName = "Robin Lane",
            HireDate = new DateOnly(2020, 1, 1),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "State University",
            AcademicTerm = "Fall 2025",
            TermStart = new DateOnly(2025, 8, 25),
            TermEnd = new DateOnly(2025, 12, 12),
            WorkPurpose = "Job skills",
            Courses = [new CourseCharge { CourseCode = "CS-100", Title = "Intro", TuitionPaid = 2500m, Grade = "A" }]
        }, "Robin Lane");
        await factory.SubmitDraftWithClockAsync(fall2025.Id, new DateTimeOffset(2025, 12, 20, 12, 0, 0, TimeSpan.Zero));
        await store.ReviewByManagerAsync(fall2025.Id, "endorse", "OK", "Dana Brooks");
        await store.ReviewByAdminAsync(fall2025.Id, "approve", true, true, [2500m], "OK", "HR Benefits");
        await store.RecordPaymentAsync(fall2025.Id, 2500m, new DateOnly(2026, 1, 10), "PAY-2025", "", "Payroll");

        // Spring 2026 ($1,500 Paid)
        var spring2026 = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-9503",
            EmployeeName = "Robin Lane",
            HireDate = new DateOnly(2020, 1, 1),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "State University",
            AcademicTerm = "Spring 2026",
            TermStart = new DateOnly(2026, 1, 12),
            TermEnd = new DateOnly(2026, 5, 15),
            WorkPurpose = "Job skills",
            Courses = [new CourseCharge { CourseCode = "CS-200", Title = "Data", TuitionPaid = 1500m, Grade = "A" }]
        }, "Robin Lane");
        await factory.SubmitDraftWithClockAsync(spring2026.Id, new DateTimeOffset(2026, 5, 20, 12, 0, 0, TimeSpan.Zero));
        await store.ReviewByManagerAsync(spring2026.Id, "endorse", "OK", "Dana Brooks");
        await store.ReviewByAdminAsync(spring2026.Id, "approve", true, true, [1500m], "OK", "HR Benefits");
        await store.RecordPaymentAsync(spring2026.Id, 1500m, new DateOnly(2026, 6, 1), "PAY-S26", "", "Payroll");

        // Fall 2026 ($1,000 Approved, awaiting payment; TermEnd 2026-12-11 -> benefit year 2026)
        var fall2026 = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-9503",
            EmployeeName = "Robin Lane",
            HireDate = new DateOnly(2020, 1, 1),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "State University",
            AcademicTerm = "Fall 2026",
            TermStart = new DateOnly(2026, 8, 24),
            TermEnd = new DateOnly(2026, 12, 11),
            WorkPurpose = "Job skills",
            Courses = [new CourseCharge { CourseCode = "CS-300", Title = "Analytics", TuitionPaid = 1000m, Grade = "A" }]
        }, "Robin Lane");
        await factory.SubmitDraftWithClockAsync(fall2026.Id, new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        await store.ReviewByManagerAsync(fall2026.Id, "endorse", "OK", "Dana Brooks");
        await store.ReviewByAdminAsync(fall2026.Id, "approve", true, true, [1000m], "OK", "HR Benefits");

        // Default view selects the latest term (Fall 2026) and benefit year (2026)
        var defaultHtml = AllowanceSection(await client.GetStringAsync("/User"));
        Assert.Contains("Fall 2026", defaultHtml);
        Assert.Contains("2026", defaultHtml);
        Assert.Contains("$3,000.00", TermCard(defaultHtml));   // 4000 - 1000
        Assert.Contains("$5,500.00", AnnualCard(defaultHtml)); // 8000 - (1500 + 1000); Fall 2025 excluded!

        // Switch to Fall 2025 term via query link
        var fall2025Key = Uri.EscapeDataString("Fall 2025|2025-08-25|2025-12-12");
        var switchedHtml = AllowanceSection(await client.GetStringAsync($"/User?AllowanceTerm={fall2025Key}"));
        Assert.Contains("Term: <strong>Fall 2025</strong>", switchedHtml);
        Assert.Contains("Calendar Year: <strong>2025</strong>", switchedHtml);
        Assert.Contains("$1,500.00", TermCard(switchedHtml));   // 4000 - 2500
        Assert.Contains("$5,500.00", AnnualCard(switchedHtml)); // 8000 - 2500
    }

    [Fact]
    public async Task Standard_user_without_employee_record_does_not_see_allowance_summary()
    {
        await factory.AddUserAsync("allow_noemp", "allow-noemp-password-1", Role.Standard);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("allow_noemp", "allow-noemp-password-1");

        var html = await client.GetStringAsync("/User");
        Assert.Empty(AllowanceSection(html));
    }
}

file static class IsolatedClockExtensions
{
    public static async Task SubmitDraftWithClockAsync(
        this IsolatedClaimsAppFactory factory,
        string claimId,
        DateTimeOffset utcNow)
    {
        var previous = factory.Clock.GetUtcNow();
        factory.Clock.SetUtcNow(utcNow);
        try
        {
            await factory.SubmitDraftAsync(claimId);
        }
        finally
        {
            factory.Clock.SetUtcNow(previous);
        }
    }
}
