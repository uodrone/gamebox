using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.Matchmaking.Dtos;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Matchmaking.Services;

public sealed class QuickMatchService(QuickMatchQueue queue, GameCatalog catalog, ICurrentPlayer currentPlayer, IOptions<GameBoxOptions> options)
    : IQuickMatchService
{
    public async Task<QuickMatchDto> FindAsync(QuickMatchRequest request, CancellationToken ct)
    {
        if (catalog.FindMode(request.Game, request.Mode) is null)
        {
            throw new NotFoundException(ErrorCodes.UnknownGame, "Такой игры или режима нет");
        }
        var r = await queue.EnqueueAsync(currentPlayer.Required, request.Game, request.Mode,
            TimeSpan.FromSeconds(options.Value.QuickMatchWaitSeconds), ct);
        var status = r.Ticket is not null ? "matched" : r.TimedOut ? "timeout" : "cancelled";
        return new QuickMatchDto(status, r.RoomCode, r.Ticket, r.Seat);
    }

    public bool Cancel() => queue.Cancel(currentPlayer.Required);
}
