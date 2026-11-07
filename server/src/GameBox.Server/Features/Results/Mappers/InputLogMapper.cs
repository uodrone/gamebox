using GameBox.Server.Features.Results.Dtos;
using GameBox.Server.Features.Results.Entities;
using GameBox.Server.Features.Results.Services;

namespace GameBox.Server.Features.Results.Mappers;

public static class InputLogMapper
{
    public static InputLog ToEntity(SoloResultRequest request, string playerId, Guid id, DateTimeOffset createdAt) =>
        new(id, request.Game, "solo", playerId, request.Seed, request.EndTick, request.Version,
            request.Log.Length, request.Score, InputLogCodec.Encode(request.Log), createdAt);
}
