using CIDM4390Final.Auth;
using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using CIDM4390Final.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Cookie login over our own User store, not ASP.NET Core Identity (ADR-0001).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";

        // A browser-session cookie (sign-in never sets IsPersistent, and there is no "Remember me")
        // that also ends after 30 minutes without a request.
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = context =>
        {
            // Sliding expiration alone only renews once half the time has passed; renew on every request
            // so the 30 minutes always count from the last one.
            context.ShouldRenew = true;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, policy => policy.RequireRole(nameof(Role.Admin)))
    .AddPolicy(Policies.Standard, policy => policy.RequireRole(nameof(Role.Standard)));

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<UserCredentials>();

builder.Services.AddRazorPages(options =>
{
    // Whole folders, so every page added to a Portal later is protected too.
    options.Conventions.AuthorizeFolder(PortalPaths.Dashboard(Portal.Admin), Policies.Admin);
    options.Conventions.AuthorizeFolder(PortalPaths.Dashboard(Portal.User), Policies.Standard);
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TuitionClaimStore>();
builder.Services.AddScoped<EmployeePortalService>();
builder.Services.AddScoped<EmployeeDirectory>();

var app = builder.Build();

await app.Services.GetRequiredService<TuitionClaimStore>().InitializeAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    await DevelopmentData.InitializeAsync(app.Services);
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
