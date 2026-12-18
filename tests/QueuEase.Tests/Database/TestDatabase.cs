using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Seeding;
using QueuEase.Services;
using QueuEase.Services.Contracts;
using QueuEase.Services.Identity;

namespace QueuEase.Tests.Database;

// A temporary database with the real migrations. It is created once for all database tests and deleted at the end;
// the development database "QueuEase" is never touched. Every test creates its own organization, so tests do not disturb each other.
public sealed class TestDatabase : IAsyncLifetime
{
    private ServiceProvider provider = null!;

    public TestClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        if (DatabaseFactAttribute.Server == null)
        {
            return;
        }

        var connection = new SqlConnectionStringBuilder(DatabaseFactAttribute.Server)
        {
            InitialCatalog = $"QueuEase_Test_{Guid.NewGuid():N}",
            TrustServerCertificate = true,
        };

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<QueuEaseDbContext>(options => options.UseSqlServer(connection.ConnectionString));
        services.AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<QueuEaseDbContext>()
            .AddTokenProvider<DataProtectorTokenProvider<ApplicationUser>>(TokenOptions.DefaultProvider);
        services.AddDataProtection();
        services.AddScoped<ApprovedUserConfirmation>();
        services.AddQueuEaseServices();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IQueueNotifier, SilentNotifier>();
        provider = services.BuildServiceProvider();

        await RunAsync<QueuEaseDbContext>(db => db.Database.MigrateAsync());
    }

    public async Task DisposeAsync()
    {
        if (provider != null)
        {
            await RunAsync<QueuEaseDbContext>(db => db.Database.EnsureDeletedAsync());
            await provider.DisposeAsync();
        }
    }

    // Like one web request: a new scope with its own DbContext.
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> action) where TService : notnull
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task RunAsync<TService>(Func<TService, Task> action) where TService : notnull
    {
        await using var scope = provider.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    // The demo registration desk (4 services, 3 counters) with one user per role and two employees.
    public Task<TestPlace> CreatePlaceAsync()
    {
        return RunAsync<QueuEaseDbContext, TestPlace>(async db =>
        {
            var organization = DemoDataSeeder.CreateDemoOrganization();
            db.Add(organization);
            await db.SaveChangesAsync();

            var location = organization.Locations.Single();
            return new TestPlace(
                organization.Id,
                location.Id,
                location.KioskToken,
                location.JoinCode,
                location.Services.OrderBy(s => s.Id).Select(s => s.Id).ToArray(),
                location.Counters.OrderBy(c => c.Name).Select(c => c.Id).ToArray(),
                await AddUserAsync(db, RoleSeed.Admin, organization.Id, null),
                await AddUserAsync(db, RoleSeed.Manager, organization.Id, location.Id),
                await AddUserAsync(db, RoleSeed.Employee, organization.Id, location.Id),
                await AddUserAsync(db, RoleSeed.Employee, organization.Id, location.Id));
        });
    }

    private static async Task<string> AddUserAsync(QueuEaseDbContext db, string role, int organizationId, int? locationId)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser
        {
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            FullName = $"Тест {role}",
            OrganizationId = organizationId,
            LocationId = locationId,
            IsApproved = true,
        };
        db.Users.Add(user);
        db.UserRoles.Add(new IdentityUserRole<string>
        {
            UserId = user.Id,
            RoleId = RoleSeed.Roles.Single(r => r.Name == role).Id,
        });
        await db.SaveChangesAsync();
        return user.Id;
    }

    private sealed class SilentNotifier : IQueueNotifier
    {
        public Task QueueChangedAsync(int locationId) => Task.CompletedTask;
    }
}

// Services: 0 = appointment (A), 1 = walk-in (B), 2 = cashier, 3 = laboratory. Counters 0 and 1 serve A and B.
public record TestPlace(
    int OrganizationId, int LocationId, string KioskToken, string JoinCode,
    int[] Services, int[] Counters,
    string AdminId, string ManagerId, string EmployeeId, string SecondEmployeeId);

// A clock the tests can move.
public sealed class TestClock : TimeProvider
{
    // 10 December 2026, 10:00 in Sofia.
    public static readonly DateTimeOffset Start = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

    public DateTimeOffset Now { get; set; } = Start;

    public override DateTimeOffset GetUtcNow() => Now;
}

// All classes with this attribute share one database and run one after another (they also share the clock).
[CollectionDefinition(Name)]
public class DatabaseCollection : ICollectionFixture<TestDatabase>
{
    public const string Name = "Database";
}
