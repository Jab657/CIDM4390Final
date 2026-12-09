using System.Text.Json;
using System.Text.Json.Serialization;
using CIDM4390Final.Models;
using CIDM4390Final.Services;

namespace CIDM4390Final.Tests;

public sealed class EmployeePortalServiceTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static async Task<EmployeePortalService> CreateServiceAsync(
        TempContentRoot root,
        List<TuitionClaim> claims)
    {
        var appData = Path.Combine(root.RootPath, "App_Data");
        Directory.CreateDirectory(appData);
        await File.WriteAllTextAsync(Path.Combine(appData, "claims.json"), JsonSerializer.Serialize(claims, JsonOptions));

        var claimStore = new TuitionClaimStore(root.Environment);
        await claimStore.InitializeAsync();
        return new EmployeePortalService(claimStore);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetEmployeePortalAsync_ThrowsArgumentException_WhenEmployeeIdIsBlank(string employeeId)
    {
        using var root = new TempContentRoot();
        var service = await CreateServiceAsync(root, []);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetEmployeePortalAsync(employeeId, null, new PortalQuery()));
    }

    [Fact]
    public async Task GetEmployeePortalAsync_ReturnsOnlySignedInEmployeesClaims()
    {
        using var root = new TempContentRoot();
        var claims = new List<TuitionClaim>
        {
            MakeClaim("TR-1", "MP-1001", "Jordan Ellis", ClaimStatus.AwaitingBenefits, 1500m),
            MakeClaim("TR-2", "MP-1002", "Alex Vega", ClaimStatus.Paid, 1200m, paidAmount: 1200m, paidAt: new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc))
        };

        var service = await CreateServiceAsync(root, claims);
        var result = await service.GetEmployeePortalAsync("mp-1001", null, new PortalQuery());

        Assert.Equal("mp-1001", result.EmployeeId);
        Assert.Equal("Jordan Ellis", result.EmployeeName);
        var single = Assert.Single(result.Records);
        Assert.Equal("TR-1", single.Reference);
    }

    [Fact]
    public async Task GetEmployeePortalAsync_MapsAllClaimStatusesCorrectly()
    {
        using var root = new TempContentRoot();
        var claims = new List<TuitionClaim>
        {
            MakeClaim("TR-DRAFT", "MP-1001", "Jordan Ellis", ClaimStatus.Draft, 100m),
            MakeClaim("TR-MGR", "MP-1001", "Jordan Ellis", ClaimStatus.SubmittedToManager, 200m),
            MakeClaim("TR-RETM", "MP-1001", "Jordan Ellis", ClaimStatus.ReturnedByManager, 300m),
            MakeClaim("TR-BEN", "MP-1001", "Jordan Ellis", ClaimStatus.AwaitingBenefits, 400m),
            MakeClaim("TR-RETB", "MP-1001", "Jordan Ellis", ClaimStatus.ReturnedByBenefits, 500m),
            MakeClaim("TR-APPR", "MP-1001", "Jordan Ellis", ClaimStatus.ApprovedAwaitingPayment, 600m, approvedAmount: 550m),
            MakeClaim("TR-PAID", "MP-1001", "Jordan Ellis", ClaimStatus.Paid, 700m, paidAmount: 650m, paymentRef: "CHK-42"),
            MakeClaim("TR-DENY", "MP-1001", "Jordan Ellis", ClaimStatus.Denied, 800m, decisionReason: "Ineligible course")
        };

        var service = await CreateServiceAsync(root, claims);
        var result = await service.GetEmployeePortalAsync("MP-1001", null, new PortalQuery());
        var byRef = result.Records.ToDictionary(r => r.Reference);

        Assert.Equal(PortalStatus.Draft, byRef["TR-DRAFT"].Status);
        Assert.Equal(PortalStatus.Pending, byRef["TR-MGR"].Status);
        Assert.Equal(PortalStatus.ActionNeeded, byRef["TR-RETM"].Status);
        Assert.Equal(PortalStatus.Pending, byRef["TR-BEN"].Status);
        Assert.Equal(PortalStatus.ActionNeeded, byRef["TR-RETB"].Status);
        Assert.Equal(PortalStatus.Approved, byRef["TR-APPR"].Status);
        Assert.Equal(550m, byRef["TR-APPR"].Amount);
        Assert.Equal(PortalStatus.Paid, byRef["TR-PAID"].Status);
        Assert.Equal(650m, byRef["TR-PAID"].Amount);
        Assert.Contains("CHK-42", byRef["TR-PAID"].StatusDetail);
        Assert.Equal(PortalStatus.Denied, byRef["TR-DENY"].Status);
        Assert.Equal("Ineligible course", byRef["TR-DENY"].StatusDetail);
    }

    [Fact]
    public async Task GetEmployeePortalAsync_FiltersByDateRangeAndStatus_WhileKeepingFullSummaryTotals()
    {
        using var root = new TempContentRoot();
        var claims = new List<TuitionClaim>
        {
            MakeClaim("TR-DEC", "MP-1001", "Jordan Ellis", ClaimStatus.ApprovedAwaitingPayment, 1200m,
                approvedAmount: 1000m, approvedAt: new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc)),
            MakeClaim("TR-REV", "MP-1001", "Jordan Ellis", ClaimStatus.AwaitingBenefits, 500m),
            MakeClaim("TR-OLD", "MP-1001", "Jordan Ellis", ClaimStatus.Paid, 800m,
                paidAmount: 800m, paidAt: new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc))
        };

        var service = await CreateServiceAsync(root, claims);

        var filtered = await service.GetEmployeePortalAsync(
            "MP-1001",
            null,
            new PortalQuery(
                StartDate: new DateOnly(2026, 12, 1),
                EndDate: new DateOnly(2026, 12, 31),
                Status: PortalStatus.Approved));

        var single = Assert.Single(filtered.Records);
        Assert.Equal("TR-DEC", single.Reference);
        Assert.Equal(800m, filtered.Summary.TotalPaid);
        Assert.Equal(1500m, filtered.Summary.TotalPendingAndApproved);
        Assert.Equal(3, filtered.Summary.TotalRecordCount);
        Assert.Equal(1, filtered.Summary.FilteredRecordCount);
    }

    [Fact]
    public async Task GetEmployeePortalAsync_SortsByDateAmountAndStatus()
    {
        using var root = new TempContentRoot();
        var claims = new List<TuitionClaim>
        {
            MakeClaim("TR-LOW", "MP-1001", "Jordan Ellis", ClaimStatus.Paid, 400m,
                paidAmount: 400m, paidAt: new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)),
            MakeClaim("TR-MID", "MP-1001", "Jordan Ellis", ClaimStatus.ApprovedAwaitingPayment, 1500m,
                approvedAmount: 1500m, approvedAt: new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc)),
            MakeClaim("TR-HIGH", "MP-1001", "Jordan Ellis", ClaimStatus.AwaitingBenefits, 3000m)
        };

        var service = await CreateServiceAsync(root, claims);

        var byAmountAsc = await service.GetEmployeePortalAsync("MP-1001", null, new PortalQuery(SortBy: "Amount", SortDir: "asc"));
        Assert.Equal(["TR-LOW", "TR-MID", "TR-HIGH"], byAmountAsc.Records.Select(r => r.Reference).ToArray());

        var byAmountDesc = await service.GetEmployeePortalAsync("MP-1001", null, new PortalQuery(SortBy: "Amount", SortDir: "desc"));
        Assert.Equal(["TR-HIGH", "TR-MID", "TR-LOW"], byAmountDesc.Records.Select(r => r.Reference).ToArray());

        var byDateAsc = await service.GetEmployeePortalAsync("MP-1001", null, new PortalQuery(SortBy: "Date", SortDir: "asc"));
        Assert.Equal(["TR-HIGH", "TR-MID", "TR-LOW"], byDateAsc.Records.Select(r => r.Reference).ToArray());

        var byStatusAsc = await service.GetEmployeePortalAsync("MP-1001", null, new PortalQuery(SortBy: "Status", SortDir: "asc"));
        Assert.Equal(["Approved", "Paid", "Pending"], byStatusAsc.Records.Select(r => EmployeePortalService.FormatStatusLabel(r.Status)).ToArray());
    }

    [Fact]
    public async Task GetEmployeePortalAsync_ReturnsEmptyStateData_WhenEmployeeHasNoClaims()
    {
        using var root = new TempContentRoot();
        var claims = new List<TuitionClaim>
        {
            MakeClaim("TR-1", "MP-1001", "Jordan Ellis", ClaimStatus.Paid, 2000m, paidAmount: 2000m)
        };
        var service = await CreateServiceAsync(root, claims);

        var result = await service.GetEmployeePortalAsync("MP-1005", "Casey Lin", new PortalQuery());

        Assert.Equal("Casey Lin", result.EmployeeName);
        Assert.Empty(result.Records);
        Assert.Equal(0, result.Summary.TotalRecordCount);
        Assert.Equal(0, result.Summary.FilteredRecordCount);
        Assert.Equal(0m, result.Summary.TotalPaid);
        Assert.Equal(0m, result.Summary.TotalPendingAndApproved);
    }

    [Fact]
    public async Task GetEmployeePortalAsync_ResolvesNamePriority_SessionThenClaimsThenEmployeeId()
    {
        using var root = new TempContentRoot();
        var claims = new List<TuitionClaim>
        {
            MakeClaim("TR-1", "MP-1001", "Claim Name", ClaimStatus.Draft, 100m)
        };
        var service = await CreateServiceAsync(root, claims);

        var fromSession = await service.GetEmployeePortalAsync("MP-1001", "Session Name", new PortalQuery());
        var fromClaim = await service.GetEmployeePortalAsync("MP-1001", null, new PortalQuery());
        var fromId = await service.GetEmployeePortalAsync("MP-9999", null, new PortalQuery());

        Assert.Equal("Session Name", fromSession.EmployeeName);
        Assert.Equal("Claim Name", fromClaim.EmployeeName);
        Assert.Equal("MP-9999", fromId.EmployeeName);
    }

    [Theory]
    [InlineData(PortalStatus.Paid, "Paid")]
    [InlineData(PortalStatus.Pending, "Pending")]
    [InlineData(PortalStatus.Approved, "Approved")]
    [InlineData(PortalStatus.ActionNeeded, "Action Needed")]
    [InlineData(PortalStatus.Draft, "Draft")]
    [InlineData(PortalStatus.Denied, "Denied")]
    public void FormatStatusLabel_ReturnsExpectedDisplayText(PortalStatus status, string expected)
    {
        Assert.Equal(expected, EmployeePortalService.FormatStatusLabel(status));
    }

    private static TuitionClaim MakeClaim(
        string reference,
        string employeeId,
        string employeeName,
        ClaimStatus status,
        decimal tuitionPaid,
        decimal? approvedAmount = null,
        decimal paidAmount = 0m,
        DateTime? approvedAt = null,
        DateTime? paidAt = null,
        string? paymentRef = null,
        string? decisionReason = null) =>
        new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Reference = reference,
            EmployeeId = employeeId,
            EmployeeName = employeeName,
            School = "State University",
            AcademicTerm = "Fall 2026",
            Status = status,
            Courses = [new CourseCharge { CourseCode = "CS-101", Title = "Course", TuitionPaid = tuitionPaid, Grade = "A" }],
            CreatedAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            SubmittedAt = new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc),
            ApprovedAt = approvedAt,
            PaidAt = paidAt,
            ApprovedAmount = approvedAmount,
            PaidAmount = paidAmount,
            PaymentReference = paymentRef,
            DecisionReason = decisionReason
        };
}
