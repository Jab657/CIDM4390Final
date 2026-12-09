using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.StaticFiles;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// Downloads a document attached to one of the signed-in Employee's Claims.
/// A document on another Employee's Claim, or one that was removed, is not found.
/// </summary>
public class DocumentModel(EmployeeDirectory employees, TuitionClaimStore claims) : PageModel
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    public async Task<IActionResult> OnGetAsync(string claimId, string documentId)
    {
        if (await employees.SignedInEmployeeAsync(User) is not { } employee ||
            await claims.GetClaimAsync(claimId) is not { } claim ||
            !claim.IsFiledBy(employee.EmployeeId) ||
            await claims.GetDocumentAsync(claimId, documentId) is not { } stored ||
            !System.IO.File.Exists(stored.Path))
        {
            return NotFound();
        }

        var contentType = ContentTypes.TryGetContentType(stored.FileName, out var type) ? type : "application/octet-stream";
        return PhysicalFile(stored.Path, contentType, stored.FileName);
    }
}
