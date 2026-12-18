using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QueuEase.Data;
using QueuEase.Data.Entities;
using QueuEase.Data.Enums;
using QueuEase.Services.Contracts;
using QueuEase.Services.Identity;
using QueuEase.Services.Models;

namespace QueuEase.Tests.Database;

// Registration, approval and the rule "nobody can touch another organization or location".
[Collection(DatabaseCollection.Name)]
public class ManagementTests
{
    private readonly TestDatabase database;

    public ManagementTests(TestDatabase database)
    {
        this.database = database;
        database.Clock.Now = TestClock.Start;
    }

    // An invented password for accounts that live only in the temporary database.
    private static NewUserDto NewUser() => new("Тест Потребител", $"{Guid.NewGuid():N}@example.test", "Invented1!");

    private Task<bool> MayLogInAsync(string email) =>
        database.RunAsync<QueuEaseDbContext, bool>(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            return await new ApprovedUserConfirmation(db).IsConfirmedAsync(null!, user);
        });

    private Task<OperationResult> OrganizationsAsync(Func<IOrganizationService, Task<OperationResult>> action) => database.RunAsync(action);

    [DatabaseFact]
    public async Task NewOrganization_CanWorkOnlyAfterApproval_AndStopsWhenSuspended()
    {
        var admin = NewUser();
        var name = $"Организация {Guid.NewGuid():N}";
        Assert.True((await database.RunAsync<IAccountService, OperationResult>(a => a.RegisterOrganizationAsync(name, admin))).Succeeded);
        Assert.False(await MayLogInAsync(admin.Email));

        var row = Assert.Single(await database.RunAsync<IOrganizationService, IReadOnlyList<OrganizationRowDto>>(
            o => o.GetAllAsync(OrganizationStatus.Pending, name)));
        Assert.Equal(admin.Email, row.AdminEmail);

        await OrganizationsAsync(o => o.ActivateAsync(row.Id));
        Assert.True(await MayLogInAsync(admin.Email));

        await OrganizationsAsync(o => o.SuspendAsync(row.Id));
        Assert.False(await MayLogInAsync(admin.Email));
    }

    [DatabaseFact]
    public async Task RefusedPassword_LeavesNoOrganizationBehind()
    {
        var name = $"Организация {Guid.NewGuid():N}";

        var result = await database.RunAsync<IAccountService, OperationResult>(
            a => a.RegisterOrganizationAsync(name, NewUser() with { Password = "weak" }));

        Assert.False(result.Succeeded);
        Assert.False(await database.RunAsync<QueuEaseDbContext, bool>(db => db.Organizations.AnyAsync(o => o.Name == name)));
    }

    [DatabaseFact]
    public async Task Employee_JoinsWithTheCode_AndWaitsForTheManager()
    {
        var place = await database.CreatePlaceAsync();
        var employee = NewUser();

        Assert.False((await database.RunAsync<IAccountService, OperationResult>(a => a.RegisterEmployeeAsync("NOTACODE", employee))).Succeeded);
        Assert.True((await database.RunAsync<IAccountService, OperationResult>(a => a.RegisterEmployeeAsync(place.JoinCode, employee))).Succeeded);
        Assert.False(await MayLogInAsync(employee.Email));

        var person = Assert.Single(await database.RunAsync<IStaffService, IReadOnlyList<StaffRowDto>>(s => s.GetAllAsync(place.ManagerId, employee.Email)));
        await database.RunAsync<IStaffService, OperationResult>(s => s.SetApprovedAsync(place.ManagerId, person.Id, true));

        Assert.True(await MayLogInAsync(employee.Email));
    }

    [DatabaseFact]
    public async Task DeactivatedEmployee_LosesTheCounter_AndTheTicketGoesBack()
    {
        var place = await database.CreatePlaceAsync();
        await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(t => t.IssueAsync(place.KioskToken, place.Services[0]));
        await database.RunAsync<IWorkplaceService, OperationResult>(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));
        await database.RunAsync<IWorkplaceService, OperationResult<string>>(w => w.CallNextAsync(place.EmployeeId));

        var result = await database.RunAsync<IStaffService, OperationResult>(s => s.SetApprovedAsync(place.ManagerId, place.EmployeeId, false));

        Assert.True(result.Succeeded, result.Error);
        await database.RunAsync<QueuEaseDbContext>(async db =>
        {
            Assert.Null((await db.Counters.SingleAsync(c => c.Id == place.Counters[0])).CurrentEmployeeId);
            Assert.Equal(TicketStatus.Waiting, (await db.Tickets.SingleAsync(t => t.LocationId == place.LocationId)).Status);
        });
    }

    [DatabaseFact]
    public async Task TemporaryPassword_MustBeChanged()
    {
        var place = await database.CreatePlaceAsync();

        var result = await database.RunAsync<IStaffService, OperationResult>(
            s => s.ResetPasswordAsync(place.ManagerId, place.EmployeeId, "Temporary1!"));

        Assert.True(result.Succeeded, result.Error);
        await database.RunAsync<UserManager<ApplicationUser>>(async users =>
        {
            var user = (await users.FindByIdAsync(place.EmployeeId))!;
            Assert.True(user.MustChangePassword);
            Assert.True(await users.CheckPasswordAsync(user, "Temporary1!"));
        });
    }

    // Two organizations. The first one's manager and administrator know the ids of the second one.
    [DatabaseFact]
    public async Task NobodyCanChangeAnotherOrganization()
    {
        var own = await database.CreatePlaceAsync();
        var other = await database.CreatePlaceAsync();

        var attempts = new[]
        {
            await database.RunAsync<IServiceAdminService, OperationResult>(s => s.UpdateAsync(own.ManagerId, other.Services[0], new("Чужда", null, "Я"))),
            await database.RunAsync<IServiceAdminService, OperationResult>(s => s.SetActiveAsync(own.ManagerId, other.Services[0], false)),
            await database.RunAsync<ICounterAdminService, OperationResult>(c => c.SetActiveAsync(own.ManagerId, other.Counters[0], false)),
            await database.RunAsync<ICounterAdminService, OperationResult>(c => c.ReleaseAsync(own.ManagerId, other.Counters[0])),
            // Own counter, but a service of the other location.
            await database.RunAsync<ICounterAdminService, OperationResult>(c => c.CreateAsync(own.ManagerId, new("Гише 9", CallingMode.ArrivalOrder, [new(other.Services[0], 1)]))),
            await database.RunAsync<IStaffService, OperationResult>(s => s.SetApprovedAsync(own.ManagerId, other.EmployeeId, false)),
            await database.RunAsync<IStaffService, OperationResult>(s => s.ResetPasswordAsync(own.AdminId, other.ManagerId, "Temporary1!")),
            await database.RunAsync<IStaffService, OperationResult>(s => s.CreateManagerAsync(own.AdminId, other.LocationId, NewUser())),
            await database.RunAsync<ILocationAdminService, OperationResult>(l => l.UpdateAsync(own.AdminId, other.LocationId, "Чужд", "Адрес")),
            await database.RunAsync<IWorkplaceService, OperationResult>(w => w.OpenCounterAsync(own.EmployeeId, other.Counters[0])),
            // An employee manages nobody, and a manager does not manage managers.
            await database.RunAsync<IStaffService, OperationResult>(s => s.SetApprovedAsync(own.EmployeeId, own.SecondEmployeeId, false)),
            await database.RunAsync<IStaffService, OperationResult>(s => s.SetApprovedAsync(own.ManagerId, own.ManagerId, false)),
        };

        Assert.All(attempts, attempt => Assert.False(attempt.Succeeded));
        Assert.Null(await database.RunAsync<IServiceAdminService, ServiceRowDto?>(s => s.GetAsync(own.ManagerId, other.Services[0])));
        Assert.Null(await database.RunAsync<ICounterAdminService, CounterRowDto?>(c => c.GetAsync(own.ManagerId, other.Counters[0])));
        Assert.Null(await database.RunAsync<ILocationAdminService, LocationRowDto?>(l => l.GetAsync(own.AdminId, other.LocationId)));
    }

    [DatabaseFact]
    public async Task Service_PrefixIsUnique_AndLockedAfterTheFirstTicket()
    {
        var place = await database.CreatePlaceAsync();
        Task<OperationResult> Create(string prefix) => database.RunAsync<IServiceAdminService, OperationResult>(
            s => s.CreateAsync(place.ManagerId, new("Нова", null, prefix)));
        Task<OperationResult> Update(string name, string prefix) => database.RunAsync<IServiceAdminService, OperationResult>(
            s => s.UpdateAsync(place.ManagerId, place.Services[0], new(name, null, prefix)));

        Assert.False((await Create("А")).Succeeded); // Cyrillic, looks like the existing Latin A
        Assert.False((await Create("1")).Succeeded);
        Assert.True((await Create("н")).Succeeded);

        await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(t => t.IssueAsync(place.KioskToken, place.Services[0]));
        Assert.False((await Update("Записан час", "Ч")).Succeeded);
        Assert.True((await Update("Ново име", "A")).Succeeded);
    }

    [DatabaseFact]
    public async Task ServicePriorityCounter_CallsItsFirstServiceFirst()
    {
        var place = await database.CreatePlaceAsync();
        // Walk-in has priority 1 and appointment 2, and the appointment came first.
        var saved = await database.RunAsync<ICounterAdminService, OperationResult>(c => c.UpdateAsync(
            place.ManagerId, place.Counters[0],
            new("Гише 1", CallingMode.ServicePriority, [new(place.Services[0], 2), new(place.Services[1], 1)])));
        Assert.True(saved.Succeeded, saved.Error);
        await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(t => t.IssueAsync(place.KioskToken, place.Services[0]));
        await database.RunAsync<ITicketService, OperationResult<IssuedTicketDto>>(t => t.IssueAsync(place.KioskToken, place.Services[1]));
        await database.RunAsync<IWorkplaceService, OperationResult>(w => w.OpenCounterAsync(place.EmployeeId, place.Counters[0]));

        var called = await database.RunAsync<IWorkplaceService, OperationResult<string>>(w => w.CallNextAsync(place.EmployeeId));

        Assert.Equal("B001", called.Value);
    }

    [DatabaseFact]
    public async Task NewKioskLink_StopsTheOldOne_AndAClosedLocationStopsBoth()
    {
        var place = await database.CreatePlaceAsync();
        Task<KioskDto?> Kiosk(string token) => database.RunAsync<ITicketService, KioskDto?>(t => t.GetKioskAsync(token));
        Assert.NotNull(await Kiosk(place.KioskToken));

        await database.RunAsync<ILocationService, OperationResult>(l => l.RegenerateAsync(place.ManagerId, LocationKey.Kiosk));
        var links = await database.RunAsync<ILocationService, LocationLinksDto?>(l => l.GetLinksForUserAsync(place.ManagerId));
        Assert.Null(await Kiosk(place.KioskToken));
        Assert.NotNull(await Kiosk(links!.KioskToken));

        await database.RunAsync<ILocationAdminService, OperationResult>(l => l.SetActiveAsync(place.AdminId, place.LocationId, false));
        Assert.Null(await Kiosk(links.KioskToken));
    }
}
