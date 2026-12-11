using Microsoft.AspNetCore.Mvc;
using QueuEase.Services.Contracts;

namespace QueuEase.Web.Controllers;

// Public, read-only waiting-room screen. The token in the URL is the key (spec 5.4).
[Route("board/{token}")]
public class BoardController : Controller
{
    private readonly IBoardService boardService;

    public BoardController(IBoardService boardService)
    {
        this.boardService = boardService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string token)
    {
        var board = await boardService.GetBoardAsync(token);
        if (board == null)
        {
            return NotFound();
        }

        return View(board);
    }
}
