using System.Net;
using System.Text.RegularExpressions;
using static CIDM4390Final.Tests.ClaimFormHelpers;

namespace CIDM4390Final.Tests;

public class AttachDocumentsTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static readonly Dictionary<string, string> SomeFields = new()
    {
        ["Input.Institution"] = "Amarillo College",
        ["Input.Courses[0].CourseName"] = "Statistics",
    };

    /// <summary>Whether the page has a file input named <paramref name="name"/>.</summary>
    private static bool IsFileInput(string page, string name) =>
        Regex.Matches(page, "<input[^>]*>").Any(input =>
            input.Value.Contains($"name=\"{name}\"") && input.Value.Contains("type=\"file\""));

    [Fact]
    public async Task The_form_has_an_upload_field_for_each_document_type_and_states_the_accepted_types_and_size()
    {
        var client = await factory.SignedInEmployeeAsync("ad_form", "MP-5001", "Ari Bell");

        var form = await client.GetStringAsync(NewClaimPath);

        Assert.True(IsFileInput(form, ProofOfPaymentField));
        Assert.True(IsFileInput(form, CompletionRecordField));
        Assert.Contains("Proof of payment", form);
        Assert.Contains("Completion record", form);
        Assert.Contains("PDF, JPG or PNG files under 10 MB", form);
    }

    [Fact]
    public async Task Files_uploaded_with_Save_draft_are_listed_on_the_edit_form_and_can_be_downloaded()
    {
        var client = await factory.SignedInEmployeeAsync("ad_save", "MP-5002", "Bea Cole");

        var (_, editPath) = await client.SaveDraftAsync(SomeFields,
            Pdf(ProofOfPaymentField, "fall-receipt.pdf"),
            new Upload(CompletionRecordField, "grades.png", [0x89, 0x50, 0x4E, 0x47]));

        var links = DocumentLinks(await client.GetStringAsync(editPath));
        Assert.Equal(["fall-receipt.pdf", "grades.png"], links.Keys.Order());
        var download = await client.GetAsync(links["fall-receipt.pdf"]);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("%PDF-1.4 test", await download.Content.ReadAsStringAsync());
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_file_that_is_not_a_PDF_JPG_or_PNG_is_refused_next_to_its_field_and_the_rest_of_the_Draft_is_saved()
    {
        var client = await factory.SignedInEmployeeAsync("ad_type", "MP-5003", "Cas Diaz");

        var response = await client.PostClaimFormAsync(SomeFields, files:
        [
            new Upload(ProofOfPaymentField, "receipt.docx", [1, 2, 3]),
            Pdf(CompletionRecordField, "grades.pdf"),
        ]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("receipt.docx: Upload a PDF, JPG, or PNG document.", page);
        Assert.Equal(["grades.pdf"], DocumentLinks(page).Keys);
        Assert.Contains("value=\"Amarillo College\"", page);

        var dashboard = await client.GetStringAsync("/User");
        var reference = Assert.Single(HistoryReferences(dashboard));
        Assert.Contains($"Draft {reference} was saved, but some files were not attached.", page);
        Assert.Equal(["grades.pdf"], DocumentLinks(await client.GetStringAsync(EditLinkFor(dashboard, reference)!)).Keys);
    }

    [Fact]
    public async Task A_file_of_10_MB_is_refused_next_to_its_field_and_is_not_attached()
    {
        var client = await factory.SignedInEmployeeAsync("ad_size", "MP-5004", "Dev Ellis");
        var (_, editPath) = await client.SaveDraftAsync(SomeFields);

        var response = await client.PostClaimFormAsync(SomeFields, formPath: editPath, files:
        [
            new Upload(CompletionRecordField, "scan.pdf", new byte[10 * 1024 * 1024]),
            new Upload(CompletionRecordField, "just-under.pdf", new byte[10 * 1024 * 1024 - 1]),
        ]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("scan.pdf: Each document must be smaller than 10 MB.", page);
        Assert.Equal(["just-under.pdf"], DocumentLinks(await client.GetStringAsync(editPath)).Keys);
    }

    [Fact]
    public async Task A_sixth_document_of_one_type_is_refused_but_five_of_each_type_are_attached()
    {
        var client = await factory.SignedInEmployeeAsync("ad_six", "MP-5005", "Eve Ford");
        var (_, editPath) = await client.SaveDraftAsync(SomeFields,
            [.. Enumerable.Range(1, 4).Select(i => Pdf(ProofOfPaymentField, $"receipt-{i}.pdf"))]);

        var response = await client.PostClaimFormAsync(SomeFields, formPath: editPath, files:
        [
            Pdf(ProofOfPaymentField, "receipt-5.pdf"),
            Pdf(ProofOfPaymentField, "receipt-6.pdf"),
            .. Enumerable.Range(1, 5).Select(i => Pdf(CompletionRecordField, $"grades-{i}.pdf")),
        ]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("receipt-6.pdf: A claim can have at most five documents of each type.", page);
        var attached = DocumentLinks(await client.GetStringAsync(editPath)).Keys;
        Assert.Equal(10, attached.Count);
        Assert.DoesNotContain("receipt-6.pdf", attached);
    }

    [Fact]
    public async Task After_a_file_is_refused_on_the_new_Claim_form_saving_again_updates_the_same_Draft()
    {
        var client = await factory.SignedInEmployeeAsync("ad_again", "MP-5006", "Fin Gray");
        var refused = await client.PostClaimFormAsync(SomeFields, files: [new Upload(ProofOfPaymentField, "receipt.txt", [1])]);
        var page = await refused.Content.ReadAsStringAsync();
        var reference = Assert.Single(HistoryReferences(await client.GetStringAsync("/User")));

        // The page carries the saved Draft: post it again as the browser would, with its own token and fields.
        var draftId = Regex.Match(page, "name=\"DraftId\" value=\"([^\"]+)\"").Groups[1].Value;
        var response = await client.PostClaimFormAsync(
            new Dictionary<string, string>(SomeFields) { ["DraftId"] = draftId, ["Input.TermName"] = "Fall 2026" },
            AntiforgeryTokenIn(page), "save", NewClaimPath, [Pdf(ProofOfPaymentField, "receipt.pdf")]);
        var dashboard = await client.FollowAsync(response);

        Assert.Contains($"Draft {reference} saved.", dashboard);
        Assert.Equal([reference], HistoryReferences(dashboard));
        var form = await client.GetStringAsync(EditLinkFor(dashboard, reference)!);
        Assert.Contains("value=\"Fall 2026\"", form);
        Assert.Equal(["receipt.pdf"], DocumentLinks(form).Keys);
    }

    [Fact]
    public async Task The_new_Claim_form_cannot_save_to_another_Employees_Draft()
    {
        var owner = await factory.SignedInEmployeeAsync("ad_owner", "MP-5007", "Gil Hayes");
        var intruder = await factory.SignedInEmployeeAsync("ad_intruder", "MP-5008", "Hal Ives");
        var (_, editPath) = await owner.SaveDraftAsync(SomeFields, Pdf(ProofOfPaymentField, "private.pdf"));

        var response = await intruder.PostClaimFormAsync(
            new Dictionary<string, string>(SomeFields) { ["DraftId"] = ClaimIdFrom(editPath) },
            files: [Pdf(ProofOfPaymentField, "planted.pdf")]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(["private.pdf"], DocumentLinks(await owner.GetStringAsync(editPath)).Keys);
        var link = DocumentLinks(await owner.GetStringAsync(editPath))["private.pdf"];
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync(link)).StatusCode);
    }
}
