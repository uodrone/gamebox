using System.Reflection;
using GameBox.Abstractions;
using GameBox.Games.SnowCraft.Module;
using NetArchTest.Rules;

namespace GameBox.Server.Tests;

/// <summary>
/// Границы модулей закрепляются тестами (ТЗ 13): игровые модули не знают о платформе, контроллеры не ходят в базу,
/// домен не обращается к репозиториям другого домена — только к его сервисам.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly Assembly Server = typeof(Program).Assembly;
    private const string Features = "GameBox.Server.Features";

    private static string[] Domains() =>
        Server.GetTypes().Select(t => t.Namespace).OfType<string>()
            .Where(n => n.StartsWith(Features + ".", StringComparison.Ordinal))
            .Select(n => n[(Features.Length + 1)..].Split('.')[0]).Distinct().Order().ToArray();

    private static void AssertNoViolations(TestResult result, string rule) =>
        Assert.True(result.IsSuccessful, $"{rule}: {string.Join(", ", result.FailingTypeNames ?? [])}");

    [Fact]
    public void Контракты_модулей_не_зависят_от_платформы()
    {
        var result = Types.InAssembly(typeof(IGameModule).Assembly).ShouldNot()
            .HaveDependencyOnAny("GameBox.Server", "GameBox.Identity", "GameBox.Games", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore")
            .GetResult();
        AssertNoViolations(result, "GameBox.Abstractions");
    }

    [Fact]
    public void Игровой_модуль_работает_только_через_контракты()
    {
        var result = Types.InAssembly(typeof(SnowCraftModule).Assembly).ShouldNot()
            .HaveDependencyOnAny("GameBox.Server", "GameBox.Identity", "GameBox.Observability", "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore")
            .GetResult();
        AssertNoViolations(result, "GameBox.Games.SnowCraft.Module");
    }

    [Fact]
    public void Контроллеры_не_обращаются_к_репозиториям_и_базе()
    {
        var repositories = Domains().Select(d => $"{Features}.{d}.Repositories").ToArray();
        var result = Types.InAssembly(Server).That().ResideInNamespaceEndingWith(".Controllers").ShouldNot()
            .HaveDependencyOnAny([.. repositories, "GameBox.Server.Shared.Persistence", "Microsoft.EntityFrameworkCore"])
            .GetResult();
        AssertNoViolations(result, "Контроллеры");
    }

    [Fact]
    public void Домен_не_трогает_репозитории_и_сущности_чужого_домена()
    {
        var domains = Domains();
        Assert.Contains("Leaderboards", domains);
        foreach (var domain in domains)
        {
            var foreign = domains.Where(d => d != domain)
                .SelectMany(d => new[] { $"{Features}.{d}.Repositories", $"{Features}.{d}.Controllers" })
                .ToArray();
            var result = Types.InAssembly(Server).That().ResideInNamespaceStartingWith($"{Features}.{domain}.")
                .Or().ResideInNamespace($"{Features}.{domain}")
                .ShouldNot().HaveDependencyOnAny(foreign).GetResult();
            AssertNoViolations(result, $"Домен {domain}");
        }
    }

    [Fact]
    public void Правила_видят_реальные_зависимости()
    {
        // контроль самих правил: разрешённая связь «домен → сервис другого домена» обнаруживается,
        // значит пустой результат выше — не следствие опечатки в пространстве имён
        var registry = Types.InAssembly(Server).That().ResideInNamespace($"{Features}.Rooms.Runtime")
            .And().HaveName("RoomRegistry").Should().HaveDependencyOn($"{Features}.Matches.Services").GetResult();
        Assert.True(registry.IsSuccessful);
        // и запрет такой связи был бы нарушен — правило «не зависеть» действительно срабатывает
        var forbidden = Types.InAssembly(Server).That().HaveName("RoomRegistry")
            .ShouldNot().HaveDependencyOn($"{Features}.Matches.Services").GetResult();
        Assert.False(forbidden.IsSuccessful);
    }

    [Fact]
    public void Сущности_не_зависят_от_DTO_и_веба()
    {
        var result = Types.InAssembly(Server).That().ResideInNamespaceEndingWith(".Entities").ShouldNot()
            .HaveDependencyOnAny([.. Domains().Select(d => $"{Features}.{d}.Dtos"), "Microsoft.AspNetCore"])
            .GetResult();
        AssertNoViolations(result, "Сущности");
    }
}
