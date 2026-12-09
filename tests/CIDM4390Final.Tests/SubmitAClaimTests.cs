using System.Net;
using System.Text.RegularExpressions;
using CIDM4390Final.Domain;
using static CIDM4390Final.Tests.ClaimFormHelpers;

namespace CIDM4390Final.Tests;

/// <summary>
/// Submit on the Claim form. The test clock stands at 4 January 2027 unless a test moves it, so a Fall 2026 term
/// ending 11 December 2026 is inside the 60-day submission window.
/// </summary>
public class SubmitAClaimTests : IClassFixture<AppFactory>
{
    private readonly AppFactory factory;

    public SubmitAClaimTests(AppFactory factory)
    {
        this.factory = factory;
        // The factory is shared by the class: undo any earlier test's move of the clock. A test that moves it does
        // so before signing in, since the sign-in cookie's idle timeout reads the same clock.
        factory.Clock.SetUtcNow(At(2027, 1, 4));
    }

    /// <summary>Noon UTC on this date.</summary>
    private static DateTimeOffset At(int year, int month, int day) => new(year, month, day, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Every field Submit needs, for a term that has ended and is still inside the window.</summary>
    private static Dictionary<string, string> CompleteFields(string courseName = "Database Systems") => new()
    {
        ["Input.Institution"] = "West Texas A&M University",
        ["Input.TermName"] = "Fall 2026",
        ["Input.TermStart"] = "2026-08-24",
        ["Input.TermEnd"] = "2026-12-11",
        ["Input.WorkPurpose"] = "Builds the reporting skills my team needs.",
        ["Input.Courses[0].CourseCode"] = "CIDM 4390",
        ["Input.Courses[0].CourseName"] = courseName,
        ["Input.Courses[0].Grade"] = "A",
        ["Input.Courses[0].TuitionPaid"] = "1250.50",
    };

    private static Upload[] BothDocuments =>
        [Pdf(ProofOfPaymentField, "receipt.pdf"), Pdf(CompletionRecordField, "grades.pdf")];

    /// <summary>Posts the new Claim form as Submit.</summary>
    private static Task<HttpResponseMessage> SubmitNewAsync(
        HttpClient client, IReadOnlyDictionary<string, string> fields, params Upload[] files) =>
        client.PostClaimFormAsync(fields, action: "submit", files: files);

    /// <summary>The text of the validation summary at the top of the form, HTML-decoded.</summary>
    private static string Summary(string page) =>
        WebUtility.HtmlDecode(Regex.Match(page, """<div class="alert alert-danger[^"]*"[^>]*>(.*?)</div>""", RegexOptions.Singleline).Groups[1].Value);

    /// <summary>The inline error shown for field <paramref name="name"/>, HTML-decoded; empty when there is none.</summary>
    private static string FieldError(string page, string name) =>
        WebUtility.HtmlDecode(Regex.Match(page, $"""<span[^>]*data-valmsg-for="{Regex.Escape(name)}"[^>]*>(.*?)</span>""", RegexOptions.Singleline).Groups[1].Value);

    /// <summary>Checks a failed Submit shows <paramref name="expected"/> in the summary and kept the Claim a Draft; returns the page.</summary>
    private static async Task<string> AssertSubmitFailsAsync(HttpResponseMessage response, HttpClient client, string expected)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains(expected, Summary(page));
        await AssertOnlyClaimIsADraftAsync(client);
        return page;
    }

    /// <summary>Checks the Employee has exactly one Claim and it is still a Draft: its history row links to its edit form.</summary>
    private static async Task AssertOnlyClaimIsADraftAsync(HttpClient client)
    {
        var dashboard = await client.GetStringAsync("/User");
        var reference = Assert.Single(HistoryReferences(dashboard));
        Assert.NotNull(EditLinkFor(dashboard, reference));
    }

    [Fact]
    public async Task The_form_has_a_Submit_button_alongside_Save_draft()
    {
        var client = await factory.SignedInEmployeeAsync("sc_buttons", "MP-7001", "Ada Park");

        var form = await client.GetStringAsync(NewClaimPath);

        Assert.Matches("""<button type="submit" name="action" value="save"[^>]*>Save draft</button>""", form);
        Assert.Matches("""<button type="submit" name="action" value="submit"[^>]*>Submit</button>""", form);
    }

    [Fact]
    public async Task A_successful_Submit_returns_to_the_Dashboard_with_the_Reference_and_the_Claim_is_Pending()
    {
        var client = await factory.SignedInEmployeeAsync("sc_ok", "MP-7002", "Bo Quinn");

        var dashboard = await client.FollowAsync(await SubmitNewAsync(client, CompleteFields(), BothDocuments));

        var reference = Assert.Single(HistoryReferences(dashboard));
        Assert.Contains($"Claim {reference} submitted — awaiting manager review", WebUtility.HtmlDecode(dashboard));
        var row = Regex.Matches(dashboard, "<tr>.*?</tr>", RegexOptions.Singleline).Single(r => r.Value.Contains(reference)).Value;
        Assert.Contains("Pending", row);
        Assert.Null(EditLinkFor(dashboard, reference));
    }

    [Theory]
    [InlineData("Input.Institution", "Enter the institution.", "7101")]
    [InlineData("Input.TermName", "Enter the term name.", "7102")]
    [InlineData("Input.TermStart", "Enter the term start date.", "7103")]
    [InlineData("Input.TermEnd", "Enter the term end date.", "7104")]
    [InlineData("Input.WorkPurpose", "Explain how the coursework relates to your job.", "7105")]
    public async Task Each_missing_required_field_gives_an_inline_error_on_Submit_and_the_Draft_is_kept(string field, string error, string id)
    {
        var client = await factory.SignedInEmployeeAsync($"sc_req_{id}", $"MP-{id}", "Cy Reed");
        var fields = CompleteFields();
        fields.Remove(field);

        var response = await SubmitNewAsync(client, fields, BothDocuments);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Equal(error, FieldError(page, field));
        await AssertOnlyClaimIsADraftAsync(client);
    }

    [Theory]
    [InlineData("Input.Courses[0].CourseName", "", "Input.Courses[0].CourseName", "Enter the course name.", "7201")]
    [InlineData("Input.Courses[0].TuitionPaid", "0", "Input.Courses[0].TuitionPaid", "Tuition paid must be more than zero.", "7202")]
    [InlineData("Input.Courses[0].TuitionPaid", "", "Input.Courses[0].TuitionPaid", "Tuition paid must be more than zero.", "7203")]
    [InlineData("Input.Courses[0].Grade", "", "Input.Courses[0].Grade", "Select a grade.", "7204")]
    [InlineData("Input.Courses[0].Grade", "Z", "Input.Courses[0].Grade", "Select a valid grade (A through F, Pass, or Fail).", "7205")]
    public async Task A_course_with_no_name_or_no_tuition_paid_gives_an_inline_error_on_Submit(
        string field, string value, string errorField, string error, string id)
    {
        var client = await factory.SignedInEmployeeAsync($"sc_course_{id}", $"MP-{id}", "Di Shaw");
        var fields = CompleteFields();
        fields[field] = value;

        var response = await SubmitNewAsync(client, fields, BothDocuments);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(error, FieldError(await response.Content.ReadAsStringAsync(), errorField));
    }

    [Fact]
    public async Task Submit_with_no_courses_asks_for_a_course_name_and_tuition_paid()
    {
        var client = await factory.SignedInEmployeeAsync("sc_nocourse", "MP-7301", "Ed Tran");
        var fields = CompleteFields();
        fields.Remove("Input.Courses[0].CourseCode");
        fields.Remove("Input.Courses[0].CourseName");
        fields.Remove("Input.Courses[0].Grade");
        fields.Remove("Input.Courses[0].TuitionPaid");

        var response = await SubmitNewAsync(client, fields, BothDocuments);

        var page = await response.Content.ReadAsStringAsync();
        Assert.Equal("Enter the course name.", FieldError(page, "Input.Courses[0].CourseName"));
        Assert.Equal("Select a grade.", FieldError(page, "Input.Courses[0].Grade"));
        Assert.Equal("Tuition paid must be more than zero.", FieldError(page, "Input.Courses[0].TuitionPaid"));
    }

    [Fact]
    public async Task Save_draft_does_not_require_the_Submit_only_fields()
    {
        var client = await factory.SignedInEmployeeAsync("sc_partial", "MP-7302", "Fay Urban");

        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.Courses[0].TuitionPaid"] = "0",
        }));

        var reference = Assert.Single(HistoryReferences(dashboard));
        Assert.Contains($"Draft {reference} saved.", dashboard);
    }

    [Theory]
    [InlineData(2026, 12, 11)]
    [InlineData(2027, 2, 9)]
    public async Task Submit_succeeds_from_the_day_the_term_ends_until_60_days_after(int year, int month, int day)
    {
        factory.Clock.SetUtcNow(At(year, month, day));
        var client = await factory.SignedInEmployeeAsync($"sc_window_{month}", $"MP-740{month}", "Gus Vale");

        var dashboard = await client.FollowAsync(await SubmitNewAsync(client, CompleteFields(), BothDocuments));

        Assert.Contains("submitted — awaiting manager review", WebUtility.HtmlDecode(dashboard));
    }

    [Fact]
    public async Task Submitting_before_the_term_ends_is_refused_with_a_message_in_the_summary()
    {
        factory.Clock.SetUtcNow(At(2026, 12, 10));
        var client = await factory.SignedInEmployeeAsync("sc_early", "MP-7411", "Hal West");

        await AssertSubmitFailsAsync(await SubmitNewAsync(client, CompleteFields(), BothDocuments), client,
            "The term has not ended yet. You can submit this claim once the term ends.");
    }

    [Fact]
    public async Task Submitting_more_than_60_days_after_the_term_ended_is_refused_with_a_message_in_the_summary()
    {
        factory.Clock.SetUtcNow(At(2027, 2, 10));
        var client = await factory.SignedInEmployeeAsync("sc_late", "MP-7412", "Ida Xu");

        await AssertSubmitFailsAsync(await SubmitNewAsync(client, CompleteFields(), BothDocuments), client,
            "More than 60 days have passed since the term ended, so this claim can no longer be submitted.");
    }

    [Theory]
    [InlineData(true, false, "Attach a Completion record before submitting.")]
    [InlineData(false, true, "Attach a Proof of payment before submitting.")]
    [InlineData(false, false, "Attach a Proof of payment and a Completion record before submitting.")]
    public async Task Submitting_without_a_document_type_names_what_is_missing(bool payment, bool completion, string message)
    {
        var client = await factory.SignedInEmployeeAsync($"sc_docs_{payment}_{completion}", $"MP-75{(payment ? 1 : 0)}{(completion ? 1 : 0)}", "Jo Yates");
        Upload[] files =
        [
            .. payment ? [Pdf(ProofOfPaymentField, "receipt.pdf")] : Array.Empty<Upload>(),
            .. completion ? [Pdf(CompletionRecordField, "grades.pdf")] : Array.Empty<Upload>(),
        ];

        await AssertSubmitFailsAsync(await SubmitNewAsync(client, CompleteFields(), files), client, message);
    }

    [Fact]
    public async Task Submitting_an_expense_already_on_another_of_the_Employees_Claims_for_the_term_is_refused()
    {
        var client = await factory.SignedInEmployeeAsync("sc_dup", "MP-7601", "Kit Zane");
        await client.FollowAsync(await SubmitNewAsync(client, CompleteFields(), BothDocuments));

        var response = await SubmitNewAsync(client, CompleteFields(), BothDocuments);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("This claim includes an expense already on another of your claims for the same term.",
            Summary(await response.Content.ReadAsStringAsync()));
        var dashboard = await client.GetStringAsync("/User");
        Assert.Equal(2, HistoryReferences(dashboard).Count);
        Assert.Single(HistoryReferences(dashboard), reference => EditLinkFor(dashboard, reference) is not null);
    }

    public static TheoryData<string, EmploymentDetails> IneligibleEmployees => new()
    {
        { "7701", AppFactory.EligibleEmployment with { IsActive = false } },
        { "7702", AppFactory.EligibleEmployment with { IsFullTime = false } },
        // 90 days of service fall on 30 August 2026, after the term starts on 24 August.
        { "7703", AppFactory.EligibleEmployment with { HireDate = new DateOnly(2026, 6, 1) } },
    };

    [Theory]
    [MemberData(nameof(IneligibleEmployees))]
    public async Task An_ineligible_Employee_is_told_the_eligibility_rule(string id, EmploymentDetails employment)
    {
        var client = await factory.SignedInEmployeeAsync($"sc_inelig_{id}", $"MP-{id}", "Lee Abbot", employment);

        await AssertSubmitFailsAsync(await SubmitNewAsync(client, CompleteFields(), BothDocuments), client,
            "Only active, full-time employees with at least 90 days of service when the term started can submit a claim.");
    }

    [Fact]
    public async Task An_Employee_with_an_incomplete_profile_can_Save_draft_but_not_Submit()
    {
        var client = await factory.SignedInEmployeeAsync("sc_incomplete", "MP-7801", "Max Bloom",
            AppFactory.EligibleEmployment with { HireDate = null });
        var (_, editPath) = await client.SaveDraftAsync(CompleteFields(), BothDocuments);

        var response = await client.PostClaimFormAsync(CompleteFields(), action: "submit", formPath: editPath);

        await AssertSubmitFailsAsync(response, client, "Your employee profile is incomplete — contact HR Benefits.");
    }

    [Fact]
    public async Task An_incomplete_profile_is_reported_before_anything_the_Employee_could_fix_themselves()
    {
        var client = await factory.SignedInEmployeeAsync("sc_incomplete_first", "MP-7802", "Ned Cruz",
            AppFactory.EligibleEmployment with { HireDate = null });

        var page = await AssertSubmitFailsAsync(await SubmitNewAsync(client, CompleteFields()), client,
            "Your employee profile is incomplete — contact HR Benefits.");

        Assert.DoesNotContain("Attach", Summary(page));
    }

    [Fact]
    public async Task After_a_failed_Submit_the_data_and_documents_are_kept_and_resubmitting_sends_the_same_Claim()
    {
        var client = await factory.SignedInEmployeeAsync("sc_retry", "MP-7901", "Nia Cole");
        var fields = CompleteFields();
        fields.Remove("Input.WorkPurpose");

        var failed = await SubmitNewAsync(client, fields, BothDocuments);

        var page = await failed.Content.ReadAsStringAsync();
        Assert.Equal("West Texas A&M University", FieldValue(page, "Input.Institution"));
        Assert.Equal("Database Systems", FieldValue(page, "Input.Courses[0].CourseName"));
        Assert.Equal(["grades.pdf", "receipt.pdf"], DocumentLinks(page).Keys.Order());
        var reference = Assert.Single(HistoryReferences(await client.GetStringAsync("/User")));

        // Post the page again as the browser would: its own token and Draft, the missing field filled in, no new files.
        var draftId = Regex.Match(page, "name=\"DraftId\" value=\"([^\"]+)\"").Groups[1].Value;
        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(
            CompleteFields().Append(new("DraftId", draftId)).ToDictionary(),
            AntiforgeryTokenIn(page), "submit", NewClaimPath));

        Assert.Contains($"Claim {reference} submitted — awaiting manager review", WebUtility.HtmlDecode(dashboard));
        Assert.Equal([reference], HistoryReferences(dashboard));
    }

    [Fact]
    public async Task A_Draft_reopened_from_the_history_can_be_submitted_and_its_edit_form_is_then_not_found()
    {
        var client = await factory.SignedInEmployeeAsync("sc_edit", "MP-7902", "Oto Dahl");
        var (reference, editPath) = await client.SaveDraftAsync(CompleteFields(), BothDocuments);

        var dashboard = await client.FollowAsync(
            await client.PostClaimFormAsync(CompleteFields(), action: "submit", formPath: editPath));

        Assert.Contains($"Claim {reference} submitted — awaiting manager review", WebUtility.HtmlDecode(dashboard));
        Assert.Equal([reference], HistoryReferences(dashboard));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(editPath)).StatusCode);
    }
}
