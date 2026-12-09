using System.Security.Claims;
using CIDM4390Final.Auth;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.FileProviders;

namespace CIDM4390Final.Tests;

internal sealed class TempContentRoot : IDisposable
{
    public string RootPath { get; }
    public IWebHostEnvironment Environment { get; }

    public TempContentRoot()
    {
        RootPath = Path.Combine(Path.GetTempPath(), "CIDM4390FinalTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(RootPath);
        Environment = new TestWebHostEnvironment(RootPath);
    }

    public void Dispose()
    {
        if (Directory.Exists(RootPath))
        {
            Directory.Delete(RootPath, recursive: true);
        }
    }

    private sealed class TestWebHostEnvironment(string contentRootPath) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "CIDM4390Final.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = contentRootPath;
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

internal static class PageTestHelper
{
    public static ClaimsPrincipal CreateUser(
        string username,
        Role? role,
        string? employeeId = null,
        string? employeeName = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, username) };
        if (role.HasValue)
        {
            claims.Add(new(ClaimTypes.Role, role.Value.ToString()));
        }
        if (!string.IsNullOrWhiteSpace(employeeId))
        {
            claims.Add(new(AppClaimTypes.EmployeeId, employeeId));
        }
        if (!string.IsNullOrWhiteSpace(employeeName))
        {
            claims.Add(new(AppClaimTypes.EmployeeName, employeeName));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static void AttachHttpContext(PageModel pageModel, ClaimsPrincipal? user = null)
    {
        var httpContext = new DefaultHttpContext
        {
            User = user ?? new ClaimsPrincipal(new ClaimsIdentity())
        };
        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new PageActionDescriptor(),
            new ModelStateDictionary());
        pageModel.PageContext = new PageContext(actionContext)
        {
            ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), actionContext.ModelState)
        };
    }
}
