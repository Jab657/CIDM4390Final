using System.Net;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;
using static CIDM4390Final.Tests.ClaimFormHelpers;

namespace CIDM4390Final.Tests;

public class RemoveDocumentsTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static readonly Dictionary<string, string> CompleteFields = new()
    {
        ["Input.Institution"] = "West Texas A&M University",
        ["Input.TermName"] = "Fall 2026",
        ["Input.TermStart"] = "2026-08-24",
        ["Input.TermEnd"] = "2026-12-11",
        ["Input.WorkPurpose"] = "Supports my analyst role.",
        ["Input.Courses[0].CourseName"] = "Data Mining",
        ["Input.Courses[0].Grade"] = "A",
        ["Input.Courses[0].TuitionPaid"] = "900",
    };

    [Fact]
    public async Task Removing_a_document_from_a_Draft_takes_it_off_the_list_and_it_can_no_longer_be_downloaded()
    {
        var client = await factory.SignedInEmployeeAsync("rm_draft", "MP-6001", "Ida Jones");
        var (_, editPath) = await client.SaveDraftAsync(CompleteFields,
            Pdf(ProofOfPaymentField, "wrong-receipt.pdf"),
            Pdf(ProofOfPaymentField, "right-receipt.pdf"));
        var form = await client.GetStringAsync(editPath);
        var removedLink = DocumentLinks(form)["wrong-receipt.pdf"];

        var response = await client.PostClaimFormAsync(
            new Dictionary<string, string>(CompleteFields) { ["Input.TermName"] = "Fall 2026 (typed, not saved)" },
            action: RemoveActionFor(form, "wrong-receipt.pdf"), formPath: editPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();
        Assert.Equal(["right-receipt.pdf"], DocumentLinks(page).Keys);
        Assert.Contains("value=\"Fall 2026 (typed, not saved)\"", page);
        Assert.Equal(["right-receipt.pdf"], DocumentLinks(await client.GetStringAsync(editPath)).Keys);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(removedLink)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(DocumentLinks(page)["right-receipt.pdf"])).StatusCode);
    }

    [Fact]
    public async Task Removing_a_document_from_a_Claim_awaiting_manager_review_is_refused_and_it_stays_downloadable()
    {
        var client = await factory.SignedInEmployeeAsync("rm_sub", "MP-6002", "Jo Kemp");
        var (_, editPath) = await client.SaveDraftAsync(CompleteFields, Pdf(ProofOfPaymentField, "receipt.pdf"));
        var form = await client.GetStringAsync(editPath);
        var link = DocumentLinks(form)["receipt.pdf"];
        await factory.SubmitDraftAsync(ClaimIdFrom(editPath));

        var response = await client.PostClaimFormAsync(
            CompleteFields, AntiforgeryTokenIn(form), RemoveActionFor(form, "receipt.pdf"), editPath);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(link)).StatusCode);
    }

    [Fact]
    public async Task The_Claim_store_deletes_a_removed_documents_file_and_refuses_removal_once_the_Claim_is_not_a_Draft()
    {
        // Directly against the store: over HTTP a removed document is simply not found, whether or not its file remains.
        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var claim = await store.SaveDraftAsync(new TuitionClaim
        {
            EmployeeId = "MP-6003",
            HireDate = AppFactory.EligibleEmployment.HireDate,
            School = "Amarillo College",
            AcademicTerm = "Fall 2026",
            TermStart = new DateOnly(2026, 8, 24),
            TermEnd = new DateOnly(2026, 12, 11),
            WorkPurpose = "Supports my role.",
            Courses = [new CourseCharge { Title = "Statistics", Grade = "A", TuitionPaid = 500 }],
        }, "Test");
        var documents = new List<ClaimDocument>();
        foreach (var kind in new[] { ClaimDocument.ProofOfPayment, ClaimDocument.ProofOfPayment, ClaimDocument.CompletionRecord })
        {
            using var content = new MemoryStream("%PDF-1.4 test"u8.ToArray());
            documents.Add(await store.AddEvidenceAsync(claim.Id, kind, "file.pdf", content, content.Length, "Test"));
        }
        var removedPath = (await store.GetDocumentAsync(claim.Id, documents[0].Id))!.Value.Path;
        Assert.True(File.Exists(removedPath));

        await store.RemoveDocumentAsync(claim.Id, documents[0].Id, "Test");

        Assert.False(File.Exists(removedPath));
        Assert.Null(await store.GetDocumentAsync(claim.Id, documents[0].Id));

        await store.SubmitAsync(claim.Id, "Test");
        var keptPath = (await store.GetDocumentAsync(claim.Id, documents[1].Id))!.Value.Path;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RemoveDocumentAsync(claim.Id, documents[1].Id, "Test"));
        Assert.True(File.Exists(keptPath));
        Assert.NotNull(await store.GetDocumentAsync(claim.Id, documents[1].Id));
    }
}
