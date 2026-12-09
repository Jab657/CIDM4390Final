using System.Net;

namespace CIDM4390Final.Tests;

public class ReopenADraftTests(AppFactory factory) : IClassFixture<AppFactory>
{
    /// <summary>Saves a new Draft through the form and returns its Reference and the address of its edit form, read from the history.</summary>
    private static async Task<(string Reference, string EditPath)> SaveDraftAsync(
        HttpClient client, Dictionary<string, string> fields)
    {
        var dashboard = await client.FollowAsync(await client.PostClaimFormAsync(fields));
        var reference = ClaimFormHelpers.HistoryReferences(dashboard).Single(r => dashboard.Contains($"Draft {r} saved."));
        return (reference, ClaimFormHelpers.EditLinkFor(dashboard, reference)!);
    }

    [Fact]
    public async Task A_Draft_in_the_history_links_to_its_edit_form_which_shows_what_was_saved()
    {
        var client = await factory.SignedInEmployeeAsync("rd_ana", "MP-3001", "Ana Ruiz");

        var (reference, editPath) = await SaveDraftAsync(client, new Dictionary<string, string>
        {
            ["Input.Institution"] = "West Texas A&M University",
            ["Input.TermName"] = "Fall 2026",
            ["Input.TermStart"] = "2026-08-24",
            ["Input.TermEnd"] = "2026-12-11",
            ["Input.WorkPurpose"] = "Builds the reporting skills my team needs.",
            ["Input.Courses[0].CourseCode"] = "CIDM 4390",
            ["Input.Courses[0].CourseName"] = "Database Systems",
            ["Input.Courses[0].TuitionPaid"] = "1250.50",
            ["Input.Courses[0].MandatoryFees"] = "75",
            ["Input.Courses[0].ScholarshipsAndDiscounts"] = "100",
        });

        Assert.StartsWith(ClaimFormHelpers.EditClaimPathPrefix, editPath);
        var response = await client.GetAsync(editPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var form = await response.Content.ReadAsStringAsync();
        Assert.Contains(reference, form);
        Assert.Contains("Ana Ruiz", form);
        Assert.Contains("MP-3001", form);
        Assert.Contains("value=\"West Texas A&amp;M University\"", form);
        Assert.Contains("value=\"Fall 2026\"", form);
        Assert.Contains("value=\"2026-08-24\"", form);
        Assert.Contains("value=\"2026-12-11\"", form);
        Assert.Contains("Builds the reporting skills my team needs.", form);
        Assert.Contains("value=\"CIDM 4390\"", form);
        Assert.Contains("value=\"Database Systems\"", form);
        Assert.Contains("value=\"1250.50\"", form);
        Assert.Contains("value=\"75.00\"", form);
        Assert.Contains("value=\"100.00\"", form);
    }

    [Fact]
    public async Task Save_draft_on_the_edit_form_updates_the_same_Draft_and_keeps_its_Reference()
    {
        var client = await factory.SignedInEmployeeAsync("rd_ben", "MP-3002", "Ben Okafor");
        var (reference, editPath) = await SaveDraftAsync(client, new Dictionary<string, string>
        {
            ["Input.Institution"] = "Amarillo College",
            ["Input.Courses[0].CourseName"] = "Statistics",
        });

        var response = await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.Institution"] = "Amarillo College",
            ["Input.TermName"] = "Spring 2027",
            ["Input.Courses[0].CourseName"] = "Applied Statistics",
        }, formPath: editPath);
        var dashboard = await client.FollowAsync(response);

        Assert.Contains($"Draft {reference} saved.", dashboard);
        Assert.Equal([reference], ClaimFormHelpers.HistoryReferences(dashboard));
        Assert.Contains("Applied Statistics", dashboard);
        Assert.Equal(editPath, ClaimFormHelpers.EditLinkFor(dashboard, reference));
        var form = await client.GetStringAsync(editPath);
        Assert.Contains("value=\"Spring 2027\"", form);
    }

    [Fact]
    public async Task A_negative_amount_on_the_edit_form_is_shown_next_to_the_field_and_the_Draft_is_unchanged()
    {
        var client = await factory.SignedInEmployeeAsync("rd_cy", "MP-3003", "Cy Laurent");
        var (_, editPath) = await SaveDraftAsync(client, new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Ethics",
        });

        var response = await client.PostClaimFormAsync(new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Business Ethics",
            ["Input.Courses[0].TuitionPaid"] = "-1",
        }, formPath: editPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("Tuition paid cannot be negative.", page);
        Assert.Contains("value=\"Business Ethics\"", page);
        Assert.Contains("value=\"Ethics\"", await client.GetStringAsync(editPath));
    }

    [Fact]
    public async Task Another_Employees_Draft_is_not_found_by_its_address_and_cannot_be_changed()
    {
        var owner = await factory.SignedInEmployeeAsync("rd_dee", "MP-3004", "Dee Walsh");
        var intruder = await factory.SignedInEmployeeAsync("rd_eli", "MP-3005", "Eli Novak");
        var (reference, editPath) = await SaveDraftAsync(owner, new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Private Course",
        });

        var view = await intruder.GetAsync(editPath);
        Assert.Equal(HttpStatusCode.NotFound, view.StatusCode);
        Assert.DoesNotContain("Private Course", await view.Content.ReadAsStringAsync());

        // Post to the other Employee's Draft with a token from the intruder's own form.
        var token = ClaimFormHelpers.AntiforgeryTokenIn(await intruder.GetStringAsync(ClaimFormHelpers.NewClaimPath));
        var post = await intruder.PostWithTokenAsync(editPath, token, new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Hijacked Course",
        });
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);

        var ownersForm = await owner.GetStringAsync(editPath);
        Assert.Contains("value=\"Private Course\"", ownersForm);
        Assert.DoesNotContain("Hijacked Course", ownersForm);
        Assert.DoesNotContain(reference, await intruder.GetStringAsync("/User"));
    }

    [Fact]
    public async Task A_Claim_awaiting_manager_review_has_no_edit_link_and_its_edit_form_is_not_found()
    {
        var client = await factory.SignedInEmployeeAsync("rd_fay", "MP-3006", "Fay Holt");
        var (reference, editPath) = await SaveDraftAsync(client, new Dictionary<string, string>
        {
            ["Input.Institution"] = "West Texas A&M University",
            ["Input.TermName"] = "Fall 2026",
            ["Input.TermStart"] = "2026-08-24",
            ["Input.TermEnd"] = "2026-12-11",
            ["Input.WorkPurpose"] = "Supports my analyst role.",
            ["Input.Courses[0].CourseName"] = "Data Mining",
            ["Input.Courses[0].TuitionPaid"] = "900",
        });
        var token = ClaimFormHelpers.AntiforgeryTokenIn(await client.GetStringAsync(editPath));
        await factory.SubmitDraftAsync(ClaimFormHelpers.ClaimIdFrom(editPath));

        var dashboard = await client.GetStringAsync("/User");
        Assert.Contains("Awaiting manager review", dashboard);
        Assert.Null(ClaimFormHelpers.EditLinkFor(dashboard, reference));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(editPath)).StatusCode);
        var post = await client.PostWithTokenAsync(editPath, token, new Dictionary<string, string>
        {
            ["Input.Courses[0].CourseName"] = "Changed After Submit",
        });
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.DoesNotContain("Changed After Submit", await client.GetStringAsync("/User"));
    }
}
