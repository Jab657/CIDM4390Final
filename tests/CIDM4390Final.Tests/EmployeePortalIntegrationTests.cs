using System.Net;
using CIDM4390Final.Domain;

namespace CIDM4390Final.Tests;

public class EmployeePortalIntegrationTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Standard_user_linked_to_an_employee_sees_only_their_tuition_claims_on_the_User_Portal()
    {
        await factory.AddUserAsync("emp_alex", "emp-alex-password-1", Role.Standard, "MP-1002", "Alex Vega");
        var client = factory.CreateCookieClient();
        await client.SignInAsync("emp_alex", "emp-alex-password-1");

        var response = await client.GetAsync("/User");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Alex Vega", html);
        Assert.Contains("ID: MP-1002", html);
        Assert.Contains("TR-1042", html);
        Assert.Contains("TR-1030", html);
        Assert.DoesNotContain("TR-1041", html);
        Assert.DoesNotContain("TR-1043", html);
    }

    [Fact]
    public async Task User_Portal_filters_and_sorts_the_signed_in_employees_claims()
    {
        await factory.AddUserAsync("emp_alex_filter", "emp-alex-password-1", Role.Standard, "MP-1002", "Alex Vega");
        var client = factory.CreateCookieClient();
        await client.SignInAsync("emp_alex_filter", "emp-alex-password-1");

        var response = await client.GetAsync("/User?Status=Paid&SortBy=Amount&SortDir=asc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("TR-1038", html);
        Assert.Contains("TR-1035", html);
        Assert.Contains("TR-1030", html);
        Assert.DoesNotContain("TR-1042", html);
    }

    [Fact]
    public async Task Standard_user_with_no_claims_sees_the_empty_state_on_the_User_Portal()
    {
        await factory.AddUserAsync("emp_casey", "emp-casey-password-1", Role.Standard, "MP-1005", "Casey Lin");
        var client = factory.CreateCookieClient();
        await client.SignInAsync("emp_casey", "emp-casey-password-1");

        var response = await client.GetAsync("/User");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Casey Lin", html);
        Assert.Contains("No tuition reimbursement claims yet", html);
    }

    [Fact]
    public async Task Admin_user_sees_claims_overview_on_the_Admin_Portal()
    {
        await factory.AddUserAsync("emp_admin_view", "emp-admin-password-1", Role.Admin);
        var client = factory.CreateCookieClient();
        await client.SignInAsync("emp_admin_view", "emp-admin-password-1");

        var response = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1>Admin Portal</h1>", html);
        Assert.Contains("TR-1041", html);
        Assert.Contains("TR-1042", html);
    }

    [Fact]
    public async Task Temporary_stub_login_route_is_removed()
    {
        var client = factory.CreateCookieClient();

        var response = await client.GetAsync("/Login");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Header_shows_signed_in_name_and_unified_Account_Logout_form()
    {
        await factory.AddUserAsync("emp_header", "emp-header-password-1", Role.Standard, "MP-1001", "Jordan Ellis");
        var client = factory.CreateCookieClient();
        await client.SignInAsync("emp_header", "emp-header-password-1");

        var html = await client.GetStringAsync("/User");

        Assert.Contains("Jordan Ellis", html);
        Assert.Contains("action=\"/Account/Logout\"", html);
        Assert.DoesNotContain("Employee Sign In", html);
        Assert.DoesNotContain("Account Sign In", html);
    }
}
