using System.Net;
using System.Text.RegularExpressions;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class UpToFourCoursesTests(AppFactory factory) : IClassFixture<AppFactory>
{
    /// <summary>Claim form fields with an institution and <paramref name="count"/> course rows, each with a name and tuition paid.</summary>
    private static Dictionary<string, string> FormWithCourses(int count)
    {
        var fields = new Dictionary<string, string> { ["Input.Institution"] = "Amarillo College" };
        for (var i = 0; i < count; i++)
        {
            fields[$"Input.Courses[{i}].CourseName"] = $"Course Number {i + 1}";
            fields[$"Input.Courses[{i}].TuitionPaid"] = "100";
        }
        return fields;
    }

    /// <summary>Whether the page shows the "Add course" button (rendered and not hidden).</summary>
    private static bool AddCourseShown(string page) =>
        Regex.Match(page, """<button[^>]*value="add-course"[^>]*>""") is { Success: true } button &&
        !Regex.IsMatch(button.Value, @"\shidden[\s>=]");

    [Fact]
    public async Task Add_course_shows_another_blank_course_row_keeps_what_was_typed_and_saves_nothing()
    {
        var client = await factory.SignedInEmployeeAsync("uf_add", "MP-4003", "Ada Grey");
        Assert.True(AddCourseShown(await client.GetStringAsync(ClaimFormHelpers.NewClaimPath)));

        var response = await client.PostClaimFormAsync(FormWithCourses(1), action: "add-course");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("value=\"Course Number 1\"", page);
        Assert.Contains("name=\"Input.Courses[1].CourseName\"", page);
        Assert.DoesNotContain("name=\"Input.Courses[2].CourseName\"", page);
        Assert.True(AddCourseShown(page));
        Assert.Empty(ClaimFormHelpers.HistoryReferences(await client.GetStringAsync("/User")));
    }

    [Fact]
    public async Task Add_course_is_hidden_once_four_course_rows_are_shown()
    {
        var client = await factory.SignedInEmployeeAsync("uf_four", "MP-4004", "Bo Hart");

        var response = await client.PostClaimFormAsync(FormWithCourses(3), action: "add-course");

        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("name=\"Input.Courses[3].CourseName\"", page);
        Assert.False(AddCourseShown(page));
    }

    [Fact]
    public async Task Remove_takes_that_course_row_away_keeps_the_others_and_saves_nothing()
    {
        var client = await factory.SignedInEmployeeAsync("uf_remove", "MP-4005", "Cal Dunn");

        var response = await client.PostClaimFormAsync(FormWithCourses(3), action: "remove-course-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Equal("Course Number 1", ClaimFormHelpers.FieldValue(page, "Input.Courses[0].CourseName"));
        Assert.DoesNotContain("Course Number 2", page);
        Assert.Equal("Course Number 3", ClaimFormHelpers.FieldValue(page, "Input.Courses[1].CourseName"));
        Assert.DoesNotContain("name=\"Input.Courses[2].CourseName\"", page);
        Assert.True(AddCourseShown(page));
        Assert.Empty(ClaimFormHelpers.HistoryReferences(await client.GetStringAsync("/User")));
    }

    [Fact]
    public async Task A_Draft_with_four_courses_and_blank_amounts_saves_them_as_zero_and_reopens_with_every_course()
    {
        var client = await factory.SignedInEmployeeAsync("uf_save", "MP-4006", "Dov Lake");
        var fields = new Dictionary<string, string>
        {
            ["Input.Institution"] = "Amarillo College",
            ["Input.Courses[0].CourseName"] = "Accounting I",
            ["Input.Courses[0].TuitionPaid"] = "500",
            ["Input.Courses[1].CourseName"] = "Accounting II",
            ["Input.Courses[1].TuitionPaid"] = "400",
            ["Input.Courses[1].MandatoryFees"] = "",
            ["Input.Courses[1].ExcludedCosts"] = "",
            ["Input.Courses[1].ScholarshipsAndDiscounts"] = "",
            ["Input.Courses[2].CourseName"] = "Payroll Basics",
            ["Input.Courses[2].TuitionPaid"] = "300",
            ["Input.Courses[2].MandatoryFees"] = "25",
            ["Input.Courses[3].CourseName"] = "Tax Law",
            ["Input.Courses[3].TuitionPaid"] = "200",
            ["Input.Courses[3].ScholarshipsAndDiscounts"] = "50",
        };

        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(fields));

        var reference = Assert.Single(ClaimFormHelpers.HistoryReferences(dashboard));
        Assert.Contains($"Draft {reference} saved.", dashboard);
        // 500 + 400 + (300 + 25) + (200 - 50): blank fees and scholarships add and take away nothing.
        Assert.Contains("$1,375.00", dashboard);

        var form = await client.GetStringAsync(ClaimFormHelpers.EditLinkFor(dashboard, reference)!);
        Assert.Equal("Accounting I", ClaimFormHelpers.FieldValue(form, "Input.Courses[0].CourseName"));
        Assert.Equal("Accounting II", ClaimFormHelpers.FieldValue(form, "Input.Courses[1].CourseName"));
        Assert.Equal("Payroll Basics", ClaimFormHelpers.FieldValue(form, "Input.Courses[2].CourseName"));
        Assert.Equal("Tax Law", ClaimFormHelpers.FieldValue(form, "Input.Courses[3].CourseName"));
        Assert.Equal(0m, decimal.Parse(ClaimFormHelpers.FieldValue(form, "Input.Courses[1].MandatoryFees")!));
        Assert.Equal(0m, decimal.Parse(ClaimFormHelpers.FieldValue(form, "Input.Courses[1].ExcludedCosts")!));
        Assert.Equal(0m, decimal.Parse(ClaimFormHelpers.FieldValue(form, "Input.Courses[1].ScholarshipsAndDiscounts")!));
        Assert.False(AddCourseShown(form));
    }

    [Fact]
    public async Task Removing_a_course_from_a_reopened_Draft_and_saving_keeps_only_the_others()
    {
        var client = await factory.SignedInEmployeeAsync("uf_edit", "MP-4007", "Eve Moss");
        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(FormWithCourses(2)));
        var reference = Assert.Single(ClaimFormHelpers.HistoryReferences(dashboard));
        var editPath = ClaimFormHelpers.EditLinkFor(dashboard, reference)!;

        var removed = await client.PostClaimFormAsync(FormWithCourses(2), action: "remove-course-0", formPath: editPath);
        var shown = await removed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal("Course Number 2", ClaimFormHelpers.FieldValue(shown, "Input.Courses[0].CourseName"));
        Assert.Contains("Course Number 1", await client.GetStringAsync(editPath));

        var saved = await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Course Number 2",
            ["Input.Courses[0].TuitionPaid"] = "100",
        }, formPath: editPath);
        await client.FollowAsync(saved);

        var form = await client.GetStringAsync(editPath);
        Assert.Equal("Course Number 2", ClaimFormHelpers.FieldValue(form, "Input.Courses[0].CourseName"));
        Assert.Null(ClaimFormHelpers.FieldValue(form, "Input.Courses[1].CourseName"));
    }

    [Fact]
    public async Task Posting_five_courses_is_refused_with_a_clear_error_and_saves_nothing()
    {
        var client = await factory.SignedInEmployeeAsync("uf_five", "MP-4001", "Fia Vance");

        var response = await client.PostClaimFormAsync(FormWithCourses(5));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("A claim can list at most four courses.", page);
        Assert.Empty(ClaimFormHelpers.HistoryReferences(await client.GetStringAsync("/User")));
    }

    [Fact]
    public async Task The_Claim_store_itself_refuses_to_save_a_Claim_with_five_courses()
    {
        // Directly against the store: the form refuses a fifth course before the store sees it,
        // and this proves no other route past the form can save one either.
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var claim = new TuitionClaim
        {
            EmployeeId = "MP-4002",
            Courses = Enumerable.Range(1, 5).Select(i => new CourseCharge { Title = $"Course {i}", TuitionPaid = 100 }).ToList(),
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveDraftAsync(claim, "Test"));

        Assert.Equal("A claim can list at most four courses.", error.Message);
        Assert.DoesNotContain(await store.GetClaimsAsync(), saved => saved.EmployeeId == "MP-4002");
    }
}
