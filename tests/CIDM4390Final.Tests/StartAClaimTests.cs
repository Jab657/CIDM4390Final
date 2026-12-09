using System.Net;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class StartAClaimTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string NewClaim = ClaimFormHelpers.NewClaimPath;

    private async Task<HttpClient> SignedInEmployeeAsync(string username, string employeeId, string employeeName)
    {
        await factory.AddUserAsync(username, $"{username}-password-1", Role.Standard, employeeId, employeeName);
        var client = factory.CreateCookieClient();
        await client.SignInAsync(username, $"{username}-password-1");
        return client;
    }

    [Fact]
    public async Task The_Dashboard_links_to_a_new_Claim_form_showing_the_Employees_name_and_employee_ID()
    {
        var client = await SignedInEmployeeAsync("sc_riley", "MP-2001", "Riley Park");

        var dashboard = await client.GetStringAsync("/User");
        Assert.Contains($"href=\"{NewClaim}\"", dashboard);
        Assert.Contains(">Start a claim<", dashboard);

        var response = await client.GetAsync(NewClaim);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var form = await response.Content.ReadAsStringAsync();
        Assert.Contains("Riley Park", form);
        Assert.Contains("MP-2001", form);
    }

    [Fact]
    public async Task Save_draft_with_only_some_fields_filled_creates_a_Draft_with_its_own_Reference_shown_in_the_history()
    {
        var client = await SignedInEmployeeAsync("sc_sasha", "MP-2002", "Sasha Bell");

        var first = await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.Institution"] = "West Texas A&M University",
            ["Input.Courses[0].CourseName"] = "Database Systems",
        });
        var dashboard = await client.FollowAsync(first);

        var reference = Assert.Single(ClaimFormHelpers.HistoryReferences(dashboard));
        Assert.Contains($"Draft {reference} saved.", dashboard);
        Assert.Contains("Database Systems", dashboard);
        Assert.Matches("""<span class="[^"]*">\s*Draft\s*</span>""", dashboard);

        var second = await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.TermName"] = "Spring 2027",
        });
        var history = await client.FollowAsync(second);
        var references = ClaimFormHelpers.HistoryReferences(history);
        Assert.Equal(2, references.Count);
        Assert.Contains(reference, references);
    }

    [Fact]
    public async Task A_Draft_is_filed_under_the_signed_in_Employee_whatever_employee_ID_the_posted_form_names()
    {
        var client = await SignedInEmployeeAsync("sc_tess", "MP-2003", "Tess Moreno");
        var other = await SignedInEmployeeAsync("sc_other", "MP-2004", "Omar Reyes");

        var response = await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Networking Basics",
            ["EmployeeId"] = "MP-2004",
            ["Input.EmployeeId"] = "MP-2004",
            ["Employee.EmployeeId"] = "MP-2004",
            ["Input.EmployeeName"] = "Omar Reyes",
        });
        var mine = await client.FollowAsync(response);

        var reference = Assert.Single(ClaimFormHelpers.HistoryReferences(mine));
        var theirs = await other.GetStringAsync("/User");
        Assert.DoesNotContain(reference, theirs);
        Assert.DoesNotContain("Networking Basics", theirs);
    }

    [Theory]
    [InlineData("Input.Courses[0].TuitionPaid", "-1", "Input.Courses[0].TuitionPaid", "Tuition paid cannot be negative.")]
    [InlineData("Input.Courses[0].MandatoryFees", "-0.01", "Input.Courses[0].MandatoryFees", "Mandatory fees cannot be negative.")]
    [InlineData("Input.Courses[0].ScholarshipsAndDiscounts", "-50", "Input.Courses[0].ScholarshipsAndDiscounts", "Scholarships and discounts cannot be negative.")]
    [InlineData("Input.TermStart", "2026-12-01", "Input.TermEnd", "Term end cannot be before term start.")]
    public async Task A_negative_amount_or_a_term_end_before_the_term_start_is_shown_next_to_the_field_and_nothing_is_saved(
        string field, string value, string errorField, string error)
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var client = await SignedInEmployeeAsync($"sc_bad_{unique}", $"MP-{unique}", "Val Idate");
        var fields = new Dictionary<string, string>
        {
            ["Input.Institution"] = "Amarillo College",
            ["Input.TermEnd"] = "2026-11-30",
            ["Input.Courses[0].CourseName"] = "Statistics",
            [field] = value,
        };

        var response = await client.PostClaimFormAsync(fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Matches(
            $"""<span class="[^"]*field-validation-error[^"]*" data-valmsg-for="{System.Text.RegularExpressions.Regex.Escape(errorField)}"[^>]*>{System.Text.RegularExpressions.Regex.Escape(error)}</span>""",
            page);
        Assert.Contains("value=\"Amarillo College\"", page);
        Assert.Empty(ClaimFormHelpers.HistoryReferences(await client.GetStringAsync("/User")));
    }

    [Fact]
    public async Task The_field_rules_are_also_checked_in_the_browser_before_the_form_is_sent()
    {
        var client = await SignedInEmployeeAsync("sc_uma", "MP-2005", "Uma Shah");

        var form = await client.GetStringAsync(NewClaim);

        Assert.Contains("/lib/jquery-validation/dist/jquery.validate.min.js", form);
        Assert.Contains("/lib/jquery-validation-unobtrusive/dist/jquery.validate.unobtrusive.min.js", form);
        Assert.Contains("/js/claim-form.js", form);
        foreach (var (amount, message) in new[]
                 {
                     ("TuitionPaid", "Tuition paid cannot be negative."),
                     ("MandatoryFees", "Mandatory fees cannot be negative."),
                     ("ScholarshipsAndDiscounts", "Scholarships and discounts cannot be negative."),
                 })
        {
            Assert.Matches(
                $"""<input[^>]*data-val-range="{message}"[^>]*data-val-range-min="0"[^>]*name="Input.Courses\[0\].{amount}"[^>]*>""",
                form);
        }
        Assert.Matches(
            """<input[^>]*data-val-notbefore="Term end cannot be before term start."[^>]*data-val-notbefore-other="TermStart"[^>]*name="Input.TermEnd"[^>]*>""",
            form);
    }

    [Fact]
    public async Task An_Admin_who_opens_the_new_Claim_form_is_sent_to_the_Admin_Portal_with_Access_denied()
    {
        await factory.AddUserAsync("sc_admin", "sc_admin-password-1", Role.Admin);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("sc_admin", "sc_admin-password-1");

        var landed = await client.GetFollowingRedirectsAsync(NewClaim);

        Assert.Equal("/Admin", landed.FinalPath);
        Assert.Contains("<h1>Admin Portal</h1>", landed.FinalBody);
        Assert.Contains(">Access denied.<", landed.FinalBody);
    }

    [Fact]
    public async Task Someone_signed_out_is_sent_to_the_login_page_and_returned_to_the_new_Claim_form_after_signing_in()
    {
        await factory.AddUserAsync("sc_vic", "sc_vic-password-1", Role.Standard, "MP-2006", "Vic Andrade");
        var client = factory.CreateCookieClient();

        var response = await client.GetAsync(NewClaim);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        var loginUrl = location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
        Assert.StartsWith("/Account/Login?", loginUrl);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(loginUrl[loginUrl.IndexOf('?')..]);
        Assert.Equal(NewClaim, query["ReturnUrl"].ToString());

        var signIn = await client.SignInAsync("sc_vic", "sc_vic-password-1", NewClaim);

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.Equal(NewClaim, signIn.Headers.Location?.OriginalString);
        var form = await client.FollowAsync(signIn);
        Assert.Contains("Vic Andrade", form);
    }

    [Fact]
    public async Task A_Standard_User_with_no_employee_record_is_told_why_on_the_Dashboard_and_cannot_use_the_form()
    {
        await factory.AddUserAsync("sc_noemp", "sc_noemp-password-1", Role.Standard);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("sc_noemp", "sc_noemp-password-1");
        const string explanation = "Your account isn't linked to an employee record";

        var dashboard = await client.GetAsync("/User");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var dashboardHtml = await dashboard.Content.ReadAsStringAsync();
        Assert.Contains(explanation, dashboardHtml);
        Assert.DoesNotContain(">Start a claim<", dashboardHtml);

        var formPage = await client.GetStringAsync(NewClaim);
        Assert.Contains(explanation, formPage);
        Assert.DoesNotContain(">Save draft<", formPage);

        var post = await client.PostAsync(NewClaim, new MultipartFormDataContent
        {
            { new StringContent("Should not be saved"), "Input.Courses[0].CourseName" },
            { new StringContent("save"), "action" },
            { new StringContent(ClaimFormHelpers.AntiforgeryTokenIn(formPage)), "__RequestVerificationToken" },
        });
        Assert.NotEqual(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Contains(explanation, await post.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Should not be saved", await client.GetStringAsync("/User"));
    }
}
