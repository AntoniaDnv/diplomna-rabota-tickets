using QueuEase.Services.Models;

namespace QueuEase.Services.Contracts;

public interface IBoardService
{
    // null when the board link is wrong or the location/organization is not active.
    Task<BoardDto?> GetBoardAsync(string boardToken);
}
