using System.Security.Cryptography;
using CIDM4390Final.Models;
using CIDM4390Final.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

/// <summary>
/// The test host must never read or write the app's real Claim data, so tests stay isolated
/// from each other and from the developer's local data.
/// </summary>
public class TestHostIsolationTests
{
    [Fact]
    public async Task Saving_a_Claim_in_the_test_host_leaves_the_real_claim_data_untouched_and_its_own_folder_is_deleted_on_dispose()
    {
        var realDataFolder = Path.Combine(FindAppProjectFolder(), "App_Data");
        var before = Snapshot(realDataFolder);

        string testDataFolder;
        using (var factory = new AppFactory())
        {
            var store = factory.Services.GetRequiredService<TuitionClaimStore>();
            await store.SaveDraftAsync(new TuitionClaim { EmployeeId = "MP-9001", EmployeeName = "Isolation Test" }, "Isolation Test");

            testDataFolder = factory.ClaimDataFolder;
            Assert.True(File.Exists(Path.Combine(testDataFolder, "claims.json")));
            Assert.Equal(before, Snapshot(realDataFolder));
        }

        Assert.False(Directory.Exists(testDataFolder));
    }

    [Fact]
    public async Task A_Draft_saved_in_the_test_host_records_the_time_set_on_the_test_clock()
    {
        using var factory = new AppFactory();
        var savedAt = new DateTimeOffset(2027, 1, 15, 9, 30, 0, TimeSpan.Zero);
        factory.Clock.SetUtcNow(savedAt);

        var store = factory.Services.GetRequiredService<TuitionClaimStore>();
        var draft = await store.SaveDraftAsync(new TuitionClaim { EmployeeId = "MP-9002", EmployeeName = "Clock Test" }, "Clock Test");

        Assert.Equal(savedAt.UtcDateTime, draft.CreatedAt);
        Assert.Equal(savedAt.UtcDateTime, Assert.Single(draft.History).At);
    }

    private static string FindAppProjectFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CIDM4390Final.csproj")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Could not find the app's project folder.");
    }

    /// <summary>Every file under the folder with a hash of its contents, or nothing if the folder is missing.</summary>
    private static List<string> Snapshot(string folder) =>
        !Directory.Exists(folder)
            ? []
            : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(path => $"{Path.GetRelativePath(folder, path)} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))}")
                .ToList();
}
