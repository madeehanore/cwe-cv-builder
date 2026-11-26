using System.Security.Claims;
using CWE.Data;
using CWE.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Razor Pages
builder.Services.AddRazorPages();

// EF Core + SQL Server
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Cookie-based authentication (session management)
// Matches the approach justified in the Investigation Report, Section 2.3.4
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;

        // A cookie is otherwise trusted for its full 7 days — even if the
        // account behind it was deleted (e.g. by an admin) or its role changed.
        // Re-check the database so removed accounts are signed out immediately
        // and role changes take effect on the next request.
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var idClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var roleClaim = context.Principal?.FindFirstValue(ClaimTypes.Role);

                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var role = int.TryParse(idClaim, out var userId)
                    ? await db.Users.Where(u => u.UserId == userId).Select(u => u.Role).FirstOrDefaultAsync()
                    : null;

                if (role is null || role != (roleClaim ?? "User"))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                }
            }
        };
    });

builder.Services.AddAuthorization();

// Allow the AI-enhancement fetch() calls in builder.js to pass their antiforgery
// token as a request header instead of a form field, since those are JSON POSTs.
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");

// HttpClient used for calling the Google Gemini API (registered here so it can
// be injected into Page Models with connection pooling handled by the framework)
builder.Services.AddHttpClient("GeminiApi", client =>
{
    // Gemini can be slow on long CVs, but a hung call should never hold a
    // request open for the framework's 100-second default.
    client.Timeout = TimeSpan.FromSeconds(45);
});
builder.Services.AddScoped<GeminiService>();

// Server-side PDF rendering (QuestPDF). Community license: free for this
// project's scale. Fonts bundled in wwwroot/fonts are registered below so the
// PDF matches the on-screen font pairings on any host.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
builder.Services.AddScoped<CvPdfService>();

var app = builder.Build();

var fontsDir = Path.Combine(app.Environment.WebRootPath, "fonts");
if (Directory.Exists(fontsDir))
{
    foreach (var fontFile in Directory.GetFiles(fontsDir, "*.ttf"))
    {
        using var stream = File.OpenRead(fontFile);
        QuestPDF.Drawing.FontManager.RegisterFont(stream);
    }
}

// Apply any pending EF Core migrations on startup so a fresh machine — or a
// fresh production database — gets its full schema without anyone having to
// run Update-Database by hand. Safe to run repeatedly: applied migrations are
// tracked in the __EFMigrationsHistory table and skipped.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.Migrate();

    // Seed the support/admin account on first run. Credentials can be overridden
    // via configuration (AdminUser:Email / AdminUser:Password) — recommended in
    // production. Runs only when the email doesn't exist yet, so it never
    // touches an already-created admin (or resets a changed password).
    var adminEmail = (app.Configuration["AdminUser:Email"] ?? "admin@cwe.com").Trim().ToLowerInvariant();
    var adminPassword = app.Configuration["AdminUser:Password"] ?? "admin123";
    if (!db.Users.Any(u => u.Email == adminEmail))
    {
        var admin = new CWE.Models.User
        {
            FullName = "CWE Admin",
            Email = adminEmail,
            Role = "Admin",
            CreatedDate = DateTime.UtcNow
        };
        admin.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<CWE.Models.User>()
            .HashPassword(admin, adminPassword);
        db.Users.Add(admin);
        db.SaveChanges();
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// Friendly branded page for 404s and other status codes (no redirect,
// so the original URL stays in the address bar).
app.UseStatusCodePagesWithReExecute("/NotFound");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();
