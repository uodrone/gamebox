using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Mappers;

public static class AccountProfileMapper
{
    public static AccountProfile ToProfile(ApplicationUser user, bool hasPassword, IList<UserLoginInfo> logins) =>
        new(user.Nick,
            user.Email,
            user.CreatedAt,
            hasPassword,
            logins.Select(l => new LinkedLogin(l.LoginProvider, l.ProviderKey, l.ProviderDisplayName ?? l.LoginProvider)).ToList(),
            // отвязать способ входа можно, только если останется другой: пароль или ещё один провайдер
            CanRemoveLogin: hasPassword || logins.Count > 1);
}
