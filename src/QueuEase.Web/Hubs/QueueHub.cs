using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Hubs;

// Live updates. Every location has one group; its screens join it and hear "QueueChanged".
// The message carries no data: the page then loads its own URL again, so all access checks stay in one place.
public class QueueHub : Hub
{
    public const string QueueChanged = "QueueChanged";

    private readonly ILocationService locationService;

    public QueueHub(ILocationService locationService)
    {
        this.locationService = locationService;
    }

    public static string GroupOf(int locationId) => $"location-{locationId}";

    // Kiosk and board: no login, the secret token is the key.
    public async Task JoinPublic(string token)
    {
        await JoinAsync(await locationService.FindIdByPublicTokenAsync(token));
    }

    // Workplace and manager screens: the location of the logged-in user.
    [Authorize]
    public async Task JoinStaff()
    {
        var userId = Context.User!.FindFirstValue(ClaimTypes.NameIdentifier)!;
        await JoinAsync(await locationService.FindIdByUserAsync(userId));
    }

    private async Task JoinAsync(int? locationId)
    {
        if (locationId != null)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupOf(locationId.Value));
        }
    }
}
