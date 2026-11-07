using FluentValidation;
using GameBox.Server.Features.Rooms.Dtos;
using GameBox.Server.Features.Rooms.Runtime;
using GameBox.Server.Features.Rooms.Services;
using GameBox.Server.Features.Rooms.Validators;

namespace GameBox.Server.Features.Rooms;

public static class RoomsFeature
{
    public static IServiceCollection AddRoomsFeature(this IServiceCollection services)
    {
        services.AddSingleton<RoomRegistry>();
        services.AddSingleton<TicketService>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddSingleton<IValidator<CreateRoomRequest>, CreateRoomRequestValidator>();
        return services;
    }
}
