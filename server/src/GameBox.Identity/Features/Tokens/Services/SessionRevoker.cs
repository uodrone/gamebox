using OpenIddict.Abstractions;

namespace GameBox.Identity.Features.Tokens.Services;

public sealed class SessionRevoker(IOpenIddictTokenManager tokens, IOpenIddictAuthorizationManager authorizations) : ISessionRevoker
{
    public async Task<int> RevokeAllAsync(string subject, CancellationToken ct)
    {
        var revoked = 0;
        await foreach (var token in tokens.FindBySubjectAsync(subject, ct))
        {
            if (await tokens.TryRevokeAsync(token, ct)) revoked++;
        }
        await foreach (var authorization in authorizations.FindBySubjectAsync(subject, ct))
        {
            await authorizations.TryRevokeAsync(authorization, ct);
        }
        return revoked;
    }
}
