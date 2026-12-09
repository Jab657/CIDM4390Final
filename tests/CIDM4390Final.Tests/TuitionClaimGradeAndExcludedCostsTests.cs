using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class TuitionClaimGradeAndExcludedCostsTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Theory]
    [InlineData("A", true)]
    [InlineData("a-", true)]
    [InlineData("B+", true)]
    [InlineData("B", true)]
    [InlineData("B-", true)]
    [InlineData("C+", true)]
    [InlineData("C", true)]
    [InlineData("Pass", true)]
    [InlineData("pass", true)]
    [InlineData("C-", false)]
    [InlineData("D+", false)]
    [InlineData("D", false)]
    [InlineData("D-", false)]
    [InlineData("F", false)]
    [InlineData("Fail", false)]
    [InlineData("", false)]
    public void HasQualifyingGrade_matches_C_or_higher_or_Pass(string grade, bool expected)
    {
        var charge = new CourseCharge { Grade = grade };

        Assert.Equal(expected, charge.HasQualifyingGrade);
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("c-", true)]
    [InlineData("D+", true)]
    [InlineData("F", true)]
    [InlineData("Pass", true)]
    [InlineData("fail", true)]
    [InlineData("Z", false)]
    [InlineData("100", false)]
    [InlineData("A+", false)]
    [InlineData("", false)]
    public void IsValidGrade_accepts_standard_and_pass_fail_grades_only(string grade, bool expected)
    {
        Assert.Equal(expected, CourseCharge.IsValidGrade(grade));
    }

    [Fact]
    public async Task Store_SaveDraftAsync_rejects_invalid_grade_and_SubmitAsync_requires_valid_grade()
    {
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();

        var invalidDraft = new TuitionClaim
        {
            EmployeeId = "MP-9901",
            Courses = [new CourseCharge { Title = "Course", TuitionPaid = 100m, Grade = "Z" }],
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveDraftAsync(invalidDraft, "Test"));

        var today = DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime);
        var noGradeDraft = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-9902",
            EmployeeName = "Test User",
            HireDate = today.AddYears(-2),
            EmployeeIsActive = true,
            EmployeeIsFullTime = true,
            School = "State University",
            AcademicTerm = "Fall 2026",
            TermStart = today.AddDays(-90),
            TermEnd = today.AddDays(-5),
            WorkPurpose = "Job skills",
            Courses = [new CourseCharge { Title = "Course", TuitionPaid = 100m, Grade = "" }],
        }, "Test User");

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SubmitAsync(noGradeDraft.Id, "Test User"));
    }
}
