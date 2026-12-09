using System.Text.RegularExpressions;
using CIDM4390Final.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public partial class EmployeeProfileTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task A_new_Claim_carries_the_Employees_name_and_profile_shown_in_the_Admin_claims_overview()
    {
        var client = await factory.SignedInEmployeeAsync(
            "ep_nina", "MP-3001", "Nina Ortiz",
            new EmploymentDetails(new DateOnly(2019, 3, 4), IsActive: true, IsFullTime: false, "Facilities", "Lee Grant"));

        var (reference, _) = await client.SaveDraftAsync(SomeCourse);

        var row = await AdminOverviewRowAsync(reference);
        Assert.Contains("Nina Ortiz", row);
        Assert.Contains("MP-3001", row);
        Assert.Contains("Facilities", row);
        Assert.Contains("Manager: Lee Grant", row);
        Assert.Contains("Hired 2019-03-04", row);
        Assert.Contains("Part-time, Active", row);
    }

    [Fact]
    public async Task An_Employee_whose_profile_has_no_hire_date_can_still_save_a_Draft_that_shows_the_hire_date_missing()
    {
        var client = await factory.SignedInEmployeeAsync(
            "ep_omar", "MP-3002", "Omar Diaz",
            new EmploymentDetails(HireDate: null, IsActive: false, IsFullTime: true, "Logistics", "Ruth Kim"));

        var (reference, _) = await client.SaveDraftAsync(SomeCourse);

        var row = await AdminOverviewRowAsync(reference);
        Assert.Contains("Hire date not recorded", row);
        Assert.Contains("Full-time, Inactive", row);
        Assert.Contains("Logistics", row);
    }

    [Fact]
    public async Task A_Claim_keeps_the_profile_it_was_started_with_after_the_profile_changes_and_a_new_Claim_takes_the_new_one()
    {
        var client = await factory.SignedInEmployeeAsync(
            "ep_ruth", "MP-3003", "Ruth Adler",
            new EmploymentDetails(new DateOnly(2017, 5, 1), IsActive: true, IsFullTime: true, "Payroll", "Ivan Holt"));
        var (first, editPath) = await client.SaveDraftAsync(SomeCourse);

        await factory.SetEmploymentAsync(
            "ep_ruth",
            new EmploymentDetails(new DateOnly(2017, 5, 1), IsActive: true, IsFullTime: false, "Treasury", "Mia Chen"));
        await client.FollowAsync(await client.PostClaimFormAsync(
            new Dictionary<string, string> { ["Input.Courses[0].CourseName"] = "Payroll Law" }, formPath: editPath));
        var (second, _) = await client.SaveDraftAsync(SomeCourse);

        var firstRow = await AdminOverviewRowAsync(first);
        Assert.Contains("Payroll", firstRow);
        Assert.Contains("Manager: Ivan Holt", firstRow);
        Assert.Contains("Full-time, Active", firstRow);
        var secondRow = await AdminOverviewRowAsync(second);
        Assert.Contains("Treasury", secondRow);
        Assert.Contains("Manager: Mia Chen", secondRow);
        Assert.Contains("Part-time, Active", secondRow);
    }

    [Fact]
    public async Task A_development_Employee_starts_Claims_with_the_complete_profile_from_configuration()
    {
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var jordan = config.GetSection("DevelopmentUsers:Employees").GetChildren()
            .Single(employee => employee["EmployeeId"] == "MP-1001");
        var client = factory.CreateCookieClient();
        await client.SignInAsync(jordan["Username"]!, jordan["Password"]!);

        var (reference, _) = await client.SaveDraftAsync(SomeCourse);

        var row = await AdminOverviewRowAsync(reference);
        Assert.Contains("Jordan Ellis", row);
        Assert.Contains("Data Services", row);
        Assert.Contains("Manager: Dana Brooks", row);
        Assert.Contains("Hired 2018-06-01", row);
        Assert.Contains("Full-time, Active", row);
    }

    [Fact]
    public async Task Seeding_again_completes_the_profile_of_an_existing_User_who_has_no_hire_date()
    {
        await factory.AddUserAsync("ep_old", "ep_old-password-1", Role.Standard, "MP-3004", "Sam Ito");
        await factory.AddUserAsync(
            "ep_old", "ep_old-password-1", Role.Standard, "MP-3004", "Sam Ito",
            new EmploymentDetails(new DateOnly(2016, 11, 7), IsActive: true, IsFullTime: true, "Legal", "Ada Ng"));
        var client = factory.CreateCookieClient();
        await client.SignInAsync("ep_old", "ep_old-password-1");

        var (reference, _) = await client.SaveDraftAsync(SomeCourse);

        var row = await AdminOverviewRowAsync(reference);
        Assert.Contains("Hired 2016-11-07", row);
        Assert.Contains("Legal", row);
        Assert.Contains("Manager: Ada Ng", row);
    }

    private static readonly Dictionary<string, string> SomeCourse = new()
    {
        ["Input.Courses[0].CourseName"] = "Building Systems",
    };

    private async Task<string> AdminOverviewRowAsync(string reference)
    {
        await factory.AddUserAsync("ep_admin", "ep-admin-password-1", Role.Admin);
        var admin = factory.CreateCookieClient();
        await admin.SignInAsync("ep_admin", "ep-admin-password-1");
        var overview = await admin.GetStringAsync("/Admin");
        return TableRows().Matches(overview)
            .Select(match => match.Value)
            .First(row =>
                row.Contains(reference) &&
                (row.Contains("Hired ") || row.Contains("Hire date not recorded")));
    }

    [GeneratedRegex("<tr>.*?</tr>", RegexOptions.Singleline)]
    private static partial Regex TableRows();
}
