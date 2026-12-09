using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CIDM4390Final.Tests;

public class UserStoreTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task The_database_refuses_a_second_User_whose_username_differs_only_in_letter_case()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Users.Add(new User("Dave", Role.Standard) { PasswordHash = "x" });
        await db.SaveChangesAsync();

        db.Users.Add(new User("DAVE", Role.Standard) { PasswordHash = "x" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
