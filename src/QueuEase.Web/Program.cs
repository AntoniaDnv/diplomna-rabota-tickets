using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Seeding;
using System.Threading.RateLimiting;
using QueuEase.Services;
using QueuEase.Services.Contracts;
using QueuEase.Services.Identity;
using QueuEase.Services.Seeding;
using QueuEase.Web;
using QueuEase.Web.Hubs;
using QueuEase.Web.Security;

var builder = WebApplication.CreateBuilder(args);

// The real value comes from User Secrets (development) or environment variables (server).
// appsettings.json keeps it empty, so no connection string ever reaches GitHub.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is empty. Set it with: " +
        "dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<value>\" --project src/QueuEase.Web");
}

// true in appsettings.Development.json, false everywhere else.
var seedDemoData = builder.Configuration.GetValue<bool>("Seeding:DemoData");

builder.Services.AddDbContext<QueuEaseDbContext>(options =>
{
    options.UseSqlServer(connectionString);

    if (seedDemoData)
    {
        // EF Core calls these after Migrate(); the seeder itself skips a non-empty database.
        options.UseSeeding(DemoDataSeeder.Seed);
        options.UseAsyncSeeding(DemoDataSeeder.SeedAsync);
    }
});

// Users and roles are stored in the same database through QueuEaseDbContext.
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        // The other password rules (digit, upper and lower case, symbol) are Identity's defaults.
        options.Password.RequiredLength = 8;

        // 5 wrong passwords lock the account for 5 minutes (protects against password guessing).
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

        // Only approved accounts may sign in; "approved" is defined in ApprovedUserConfirmation.
        options.SignIn.RequireConfirmedAccount = true;
    })
    .AddEntityFrameworkStores<QueuEaseDbContext>()
    .AddErrorDescriber<BulgarianIdentityErrors>()
    .AddClaimsPrincipalFactory<QueuEaseClaimsFactory>()
    .AddDefaultTokenProviders();

// How often the cookie's security stamp is compared with the database (the default is 30 minutes).
// After a deactivation or a suspension the user is logged out within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddScoped<IUserConfirmation<ApplicationUser>, ApprovedUserConfirmation>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";

    // JavaScript cannot read the cookie, it is sent only over HTTPS
    // and not with requests started by other sites.
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;

    // One working day; every request moves the end forward.
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Services read "now" from TimeProvider instead of DateTime.UtcNow, so tests can use a fixed time.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddQueuEaseServices();

// Live updates of the board and the staff screens.
builder.Services.AddSignalR();
builder.Services.AddScoped<IQueueNotifier, SignalRQueueNotifier>();

// The kiosk page is public, so issuing is limited per kiosk link: nobody can print thousands of tickets (spec 5.4).
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(RateLimitPolicies.Kiosk, context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Request.RouteValues["token"]?.ToString() ?? string.Empty,
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));

    // Registration is public too: at most 10 attempts a minute from one address.
    options.AddPolicy(RateLimitPolicies.Signup, context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        return new ValueTask(context.HttpContext.Response.WriteAsync(
            "Твърде много заявки. Опитайте отново след минута.", cancellationToken));
    };
});

builder.Services.AddControllersWithViews(options =>
{
    // Every POST must carry the hidden token that <form> tag helpers add (protects against CSRF).
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new MustChangePasswordFilter());
});

var app = builder.Build();

// Brings the database up to the latest migration on every start (creates it the first time).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QueuEaseDbContext>();
    await db.Database.MigrateAsync();

    if (seedDemoData)
    {
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await DemoUserSeeder.SeedAsync(db, userManager, app.Configuration["Seeding:DemoPassword"]);
        await DemoHistorySeeder.SeedAsync(db, TimeProvider.System.GetUtcNow().UtcDateTime);
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// An empty 404, 403 or 400 answer becomes our own page (HomeController.Status); the status code stays the same.
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");

app.UseHttpsRedirection();

// Dates and numbers in the Bulgarian format, whatever the language of the server is.
app.UseRequestLocalization("bg-BG");
app.UseRouting();

// After UseRouting, so the limiter can read the {token} route value.
app.UseRateLimiter();

// Who are you? (reads the login cookie) must come before What may you do?
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapHub<QueueHub>("/hubs/queue");

// /Manager/Services, /Admin/Locations, /SuperAdmin/Organizations...
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

await app.RunAsync();
