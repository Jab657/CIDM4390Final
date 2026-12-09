using CIDM4390Final.Domain;
using CIDM4390Final.Models;
using CIDM4390Final.Pages;
using CIDM4390Final.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UserPortalIndexModel = CIDM4390Final.Pages.UserPortal.IndexModel;

namespace CIDM4390Final.Tests;

public sealed class PortalPagesTests
{
    [Fact]
    public void HomeIndexModel_OnGet_RedirectsToLogin_WhenUnauthenticated()
    {
        var page = new IndexModel();
        PageTestHelper.AttachHttpContext(page);

        var result = page.OnGet();

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Account/Login", redirect.Url);
    }

    [Theory]
    [InlineData(Role.Standard, "/User")]
    [InlineData(Role.Admin, "/Admin")]
    public void HomeIndexModel_OnGet_RedirectsSignedInUserToRolePortal(Role role, string expectedUrl)
    {
        var page = new IndexModel();
        PageTestHelper.AttachHttpContext(page, PageTestHelper.CreateUser("tester", role));

        var result = page.OnGet();

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal(expectedUrl, redirect.Url);
    }

    [Fact]
    public async Task UserPortalIndexModel_OnGetAsync_RedirectsToLogin_WhenUnauthenticated()
    {
        using var root = new TempContentRoot();
        var claimStore = new TuitionClaimStore(root.Environment);
        await claimStore.InitializeAsync();

        var page = new UserPortalIndexModel(new EmployeePortalService(claimStore));
        PageTestHelper.AttachHttpContext(page);

        var result = await page.OnGetAsync();

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Account/Login", redirect.Url);
    }

    [Fact]
    public async Task UserPortalIndexModel_OnGetAsync_LoadsSignedInEmployeesClaims_AndNormalizesSort()
    {
        using var root = new TempContentRoot();
        var claimStore = new TuitionClaimStore(root.Environment);
        await claimStore.InitializeAsync();

        var user = PageTestHelper.CreateUser("alex", Role.Standard, "MP-1002", "Alex Vega");
        var page = new UserPortalIndexModel(new EmployeePortalService(claimStore))
        {
            SortBy = "unknown_column",
            SortDir = "ASC",
            Status = PortalStatus.Paid
        };
        PageTestHelper.AttachHttpContext(page, user);

        var result = await page.OnGetAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal("Date", page.SortBy);
        Assert.Equal("asc", page.SortDir);
        Assert.True(page.HasActiveFilters);
        Assert.NotEmpty(page.Portal.Records);
        Assert.All(page.Portal.Records, r => Assert.Equal(PortalStatus.Paid, r.Status));
    }

    [Fact]
    public async Task UserPortalIndexModel_OnGetAsync_FallsBackToUsername_WhenEmployeeIdClaimMissing()
    {
        using var root = new TempContentRoot();
        var claimStore = new TuitionClaimStore(root.Environment);
        await claimStore.InitializeAsync();

        var user = PageTestHelper.CreateUser("Carol", Role.Standard);
        var page = new UserPortalIndexModel(new EmployeePortalService(claimStore));
        PageTestHelper.AttachHttpContext(page, user);

        var result = await page.OnGetAsync();

        Assert.IsType<PageResult>(result);
        Assert.Equal("Carol", page.Portal.EmployeeId);
        Assert.Equal("Carol", page.Portal.EmployeeName);
        Assert.Empty(page.Portal.Records);
    }

    [Fact]
    public void UserPortalIndexModel_HelperMethods_ComputeSortDirectionIndicatorsAndFlags()
    {
        var page = new UserPortalIndexModel(null!)
        {
            SortBy = "Date",
            SortDir = "desc",
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 1)
        };

        Assert.True(page.HasActiveFilters);
        Assert.True(page.HasInvalidDateRange);
        Assert.Equal("asc", page.GetNextSortDir("Date"));
        Assert.Equal("desc", page.GetNextSortDir("Amount"));
        Assert.Equal("asc", page.GetNextSortDir("Status"));
        Assert.Equal(" ↓", page.GetSortIndicator("Date"));
        Assert.Equal("", page.GetSortIndicator("Amount"));
        Assert.Contains("paid", UserPortalIndexModel.GetStatusBadgeClass(PortalStatus.Paid));
    }
}
