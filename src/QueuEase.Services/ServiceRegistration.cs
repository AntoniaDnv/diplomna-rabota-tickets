using Microsoft.Extensions.DependencyInjection;
using QueuEase.Services.Contracts;
using QueuEase.Services.Implementations;
using QueuEase.Services.Strategies;

namespace QueuEase.Services;

// One list of all services, used by Program.cs and by the tests.
// IQueueNotifier is not here: its SignalR implementation is in Web.
public static class ServiceRegistration
{
    public static IServiceCollection AddQueuEaseServices(this IServiceCollection services)
    {
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<ITicketExpiryService, TicketExpiryService>();
        services.AddScoped<IWorkplaceService, WorkplaceService>();
        services.AddScoped<IBoardService, BoardService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<ILocationAdminService, LocationAdminService>();
        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<IServiceAdminService, ServiceAdminService>();
        services.AddScoped<ICounterAdminService, CounterAdminService>();
        services.AddScoped<IStaffService, StaffService>();
        services.AddScoped<IReportService, ReportService>();

        // WorkplaceService receives both and picks the one for the counter's calling mode.
        services.AddSingleton<ICallingStrategy, ArrivalOrderStrategy>();
        services.AddSingleton<ICallingStrategy, ServicePriorityStrategy>();

        return services;
    }
}
