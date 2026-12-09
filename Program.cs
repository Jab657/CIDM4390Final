using CIDM4390Final.Auth;
using CIDM4390Final.Data;
using CIDM4390Final.Domain;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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

var app = builder.Build();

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
