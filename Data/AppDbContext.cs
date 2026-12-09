using CIDM4390Final.Domain;
using Microsoft.EntityFrameworkCore;

namespace CIDM4390Final.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Username).IsRequired();
            user.Property(u => u.NormalizedUsername).IsRequired();
            user.HasIndex(u => u.NormalizedUsername).IsUnique();
            user.Property(u => u.PasswordHash).IsRequired();
            // Stored by name so the database reads "Admin"/"Standard", and null for no Role.
            user.Property(u => u.Role).HasConversion<string>();
            user.Ignore(u => u.Employment);
        });
    }
}
