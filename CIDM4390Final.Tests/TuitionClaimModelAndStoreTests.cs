using System.Text;
using CIDM4390Final.Models;
using CIDM4390Final.Services;

namespace CIDM4390Final.Tests;

public sealed class TuitionClaimModelAndStoreTests
{
    [Theory]
    [InlineData("A", true)]
    [InlineData("b+", true)]
    [InlineData("C", true)]
    [InlineData("Pass", true)]
    [InlineData("C-", false)]
    [InlineData("D", false)]
    [InlineData("F", false)]
    [InlineData("Fail", false)]
    [InlineData("", false)]
    public void CourseCharge_HasQualifyingGrade_EvaluatesPassingGrades(string grade, bool expected)
    {
        var course = new CourseCharge { Grade = grade };

        Assert.Equal(expected, course.HasQualifyingGrade);
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("c-", true)]
    [InlineData("Pass", true)]
    [InlineData("fail", true)]
    [InlineData("Z", false)]
    [InlineData("100", false)]
    [InlineData("", false)]
    public void CourseCharge_IsValidGrade_AcceptsStandardAndPassFailGradesOnly(string grade, bool expected)
    {
        Assert.Equal(expected, CourseCharge.IsValidGrade(grade));
    }

    [Fact]
    public void CourseCharge_AmountCalculations_RespectExclusionsDiscountsAndClamping()
    {
        var qualifying = new CourseCharge
        {
            TuitionPaid = 2000m,
            MandatoryFeesPaid = 250m,
            ExcludedCosts = 150m,
            ScholarshipsAndDiscounts = 300m,
            VerifiedEligibleAmount = 2500m,
            Grade = "B+"
        };

        Assert.Equal(2100m, qualifying.RequestedAmount);
        Assert.Equal(1950m, qualifying.CalculatedEligibleAmount);
        Assert.Equal(1950m, qualifying.EligibleAmount);

        var failing = new CourseCharge
        {
            TuitionPaid = 1000m,
            Grade = "D"
        };
        Assert.Equal(0m, failing.EligibleAmount);
    }

    [Fact]
    public void TuitionClaim_SumsRequestedAndQualifyingEligibleAmounts()
    {
        var claim = new TuitionClaim
        {
            Courses =
            [
                new CourseCharge { Title = "Passed", TuitionPaid = 1500m, Grade = "A" },
                new CourseCharge { Title = "Failed", TuitionPaid = 900m, Grade = "F" }
            ]
        };

        Assert.Equal(2400m, claim.RequestedAmount);
        Assert.Equal(1500m, claim.EligibleAmount);
    }

    [Fact]
    public async Task TuitionClaimStore_SaveDraftAsync_RejectsNegativeCosts()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var invalid = new TuitionClaim
        {
            EmployeeId = "MP-1001",
            Courses = [new CourseCharge { Title = "Bad", TuitionPaid = -10m }]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveDraftAsync(invalid, "Jordan Ellis"));
    }

    [Fact]
    public async Task TuitionClaimStore_SaveDraftAsync_RejectsInvalidGrade()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var invalid = new TuitionClaim
        {
            EmployeeId = "MP-1001",
            Courses = [new CourseCharge { Title = "Bad", TuitionPaid = 100m, Grade = "Z" }]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveDraftAsync(invalid, "Jordan Ellis"));
    }

    [Fact]
    public async Task TuitionClaimStore_SubmitAsync_RejectsMissingGrade()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var draft = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-2001",
            EmployeeName = "Test Employee",
            HireDate = today.AddYears(-2),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "Test University",
            AcademicTerm = "Fall 2026",
            TermStart = today.AddDays(-90),
            TermEnd = today.AddDays(-5),
            WorkPurpose = "Job-related technical skills",
            Courses = [new CourseCharge { Title = "Systems", TuitionPaid = 1800m, Grade = "" }]
        }, "Test Employee");

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SubmitAsync(draft.Id, "Test Employee"));
    }

    [Fact]
    public async Task TuitionClaimStore_FullLifecycle_DraftToPaid_UpdatesStatusAndAmounts()
    {
        using var root = new TempContentRoot();
        var store = new TuitionClaimStore(root.Environment);
        await store.InitializeAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var draft = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-2001",
            EmployeeName = "Test Employee",
            Department = "IT",
            ManagerName = "Manager One",
            HireDate = today.AddYears(-2),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "Test University",
            AcademicTerm = "Fall 2026",
            TermStart = today.AddDays(-90),
            TermEnd = today.AddDays(-5),
            WorkPurpose = "Job-related technical skills",
            Courses = [new CourseCharge { CourseCode = "CS-400", Title = "Systems", TuitionPaid = 1800m, Grade = "A" }]
        }, "Test Employee");

        Assert.Equal(ClaimStatus.Draft, draft.Status);
        Assert.StartsWith("TR-", draft.Reference);

        await using (var payStream = new MemoryStream(Encoding.UTF8.GetBytes("receipt")))
        {
            await store.AddEvidenceAsync(draft.Id, "Payment", "receipt.pdf", payStream, payStream.Length, "Test Employee");
        }
        await using (var gradeStream = new MemoryStream(Encoding.UTF8.GetBytes("grade")))
        {
            await store.AddEvidenceAsync(draft.Id, "Completion", "grade.png", gradeStream, gradeStream.Length, "Test Employee");
        }

        var submitted = await store.SubmitAsync(draft.Id, "Test Employee");
        Assert.Equal(ClaimStatus.SubmittedToManager, submitted.Status);

        var endorsed = await store.ReviewByManagerAsync(draft.Id, "endorse", "Aligned with role", "Manager One");
        Assert.Equal(ClaimStatus.AwaitingBenefits, endorsed.Status);

        var estimate = await store.GetApprovalEstimateAsync(draft.Id);
        Assert.Equal(1800m, estimate.PotentialApproval);

        var approved = await store.ReviewByBenefitsAsync(draft.Id, "approve", true, true, [1800m], "", "HR Benefits");
        Assert.Equal(ClaimStatus.ApprovedAwaitingPayment, approved.Status);
        Assert.Equal(1800m, approved.ApprovedAmount);

        var paid = await store.RecordPaymentAsync(draft.Id, 1800m, today, "PAY-REF-99", "", "Payroll");
        Assert.Equal(ClaimStatus.Paid, paid.Status);
        Assert.Equal(1800m, paid.PaidAmount);
        Assert.Equal("PAY-REF-99", paid.PaymentReference);
    }
}
