using ClubGear.Data;
using ClubGear.Middleware;
using ClubGear.Models;
using ClubGear.Services;
using ClubGear.Services.Abstractions;
using ClubGear.Services.Authorization;
using ClubGear.Services.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using System.Security.Claims;
using System.Threading.RateLimiting;
using ClubGear.Controllers.Api;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddClubGearCoreServices();
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<ApplicationDbContext>(sp =>
    sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequiredLength = 8;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<GermanIdentityErrorDescriber>()
    .AddDefaultTokenProviders();

builder.Services
    .AddAuthentication()
    .AddOpenIdConnect("oidc.generic", "External IdP", options =>
    {
        options.SignInScheme = IdentityConstants.ExternalScheme;
        // Placeholder so OIDC middleware doesn't reject startup validation.
        // OidcOptionsReloader overwrites this at request time from SystemConfigEntry.
        options.ClientId = "unconfigured";
        options.Authority = "https://unconfigured.invalid";
    })
    // CORE-09. An additional, non-default scheme: browser requests keep authenticating through
    // the Identity cookie, and only a request presenting an API key header uses this one.
    .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(
        ApiKeyAuthenticationOptions.DefaultScheme, _ => { });

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// CORE-56. The member picker search: 60 requests per minute per signed-in user, no queue.
// The endpoint requires authentication, so the empty partition only sees rejected callers.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Password forms: 20 requests per 15 minutes per signed-in user, else per client address. Behind a
    // reverse proxy without forwarded headers all visitors share the proxy address, so this is also a
    // global ceiling; raise it before opening the app to many users at once.
    options.AddPolicy(ClubGear.Controllers.PasswordController.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));
    options.AddPolicy(PluginPageApiController.MemberSearchRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<IApplicationSeeder>();
    await seeder.SeedAsync();

    var pluginLifecycleService = scope.ServiceProvider.GetRequiredService<IPluginLifecycleService>();
    await pluginLifecycleService.LoadActivatedAsync();

    var externalLoginService = scope.ServiceProvider.GetRequiredService<IExternalLoginService>();
    await externalLoginService.RegisterDeclaredSchemesAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseRouting();

app.UseAuthentication();
app.UseMiddleware<MaintenanceModeMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "member-singular-forward",
    pattern: "Member/{action=Index}/{id?}",
    defaults: new { controller = "Members" });

app.MapControllerRoute(
    name: "self-service-hyphen-forward",
    pattern: "Self-Service/{action=Index}/{id?}",
    defaults: new { controller = "SelfService" });

app.MapGet("/api/members", context =>
{
    context.Response.Redirect("/api/member", permanent: false);
    return Task.CompletedTask;
});

app.MapGet("/api/members/{id:int}", (HttpContext context, int id) =>
{
    context.Response.Redirect($"/api/member/{id}", permanent: false);
    return Task.CompletedTask;
});

app.Run();

// Expose Program for WebApplicationFactory in integration tests.
public partial class Program { }
