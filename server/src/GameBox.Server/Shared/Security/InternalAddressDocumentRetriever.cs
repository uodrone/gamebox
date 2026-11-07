using Microsoft.IdentityModel.Protocols;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Загрузка метаданных и JWKS Identity по внутреннему адресу (сеть Docker), хотя в документах указан публичный issuer.
/// Издатель токенов при этом проверяется по-прежнему по публичному адресу.
/// </summary>
public sealed class InternalAddressDocumentRetriever(string publicBase, string internalBase, bool requireHttps) : IDocumentRetriever
{
    private readonly HttpDocumentRetriever _inner = new() { RequireHttps = requireHttps };

    public Task<string> GetDocumentAsync(string address, CancellationToken cancel) =>
        _inner.GetDocumentAsync(Rewrite(address), cancel);

    public string Rewrite(string address) =>
        address.StartsWith(publicBase, StringComparison.OrdinalIgnoreCase)
            ? internalBase + address[publicBase.Length..]
            : address;
}
