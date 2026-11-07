using GameBox.Identity.Features.Accounts.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Identity.Shared.Persistence;

/// <summary>
/// База Identity (своя, отдельная от GameBox; ТЗ 2.6): пользователи ASP.NET Core Identity и сущности OpenIddict
/// (клиенты, области, авторизации, токены). Связь с GameBox — только через sub в токене.
/// </summary>
public sealed class IdentityDb(DbContextOptions<IdentityDb> options) : IdentityDbContext<ApplicationUser>(options), IUnitOfWork
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.UseOpenIddict();
        builder.ApplyConfigurationsFromAssembly(typeof(IdentityDb).Assembly);
    }
}
