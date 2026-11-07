using GameBox.Abstractions;

namespace GameBox.Server.Features.Games.Services;

/// <summary>Реестр подключённых игровых модулей. Новая игра = новый модуль, зарегистрированный в DI.</summary>
public sealed class GameCatalog(IEnumerable<IGameModule> modules)
{
    private readonly Dictionary<string, IGameModule> _modules = modules.ToDictionary(m => m.Info.Id, StringComparer.Ordinal);

    public IEnumerable<IGameModule> All => _modules.Values;

    public IGameModule? Find(string gameId) => _modules.GetValueOrDefault(gameId);

    public (IGameModule Module, GameModeInfo Mode)? FindMode(string gameId, string mode)
    {
        var module = Find(gameId);
        var info = module?.Info.Modes.FirstOrDefault(m => m.Id == mode);
        return module is not null && info is not null ? (module, info) : null;
    }
}
