using System.Security.Claims;
using Buteco.Api.Infrastructure;
using Buteco.Api.Users;

namespace Buteco.Api.OutboundAuth;

/// <summary>
/// A política da credencial salva quando o destino muda com o tipo mantido (change
/// mcp-url-credencial-por-papel, D1 a D3; #324; extraída do endpoint de atualização do MCP pela change
/// autenticacao-de-saida-compartilhada, D4). Com a credencial em branco, a credencial salva só é
/// mantida para o Admin pelo papel gravado, relido do banco nesta requisição, e não pelo claim do
/// token. Token sem usuário e usuário inativo ficam do lado de quem não é Admin. Com a credencial
/// informada, ou com <see cref="OutboundAuthType.None"/>, não há o que decidir, e não há consulta.
/// Quem pode editar cada campo de destino é decisão anterior, da rota.
/// </summary>
public static class UrlChangeCredentialPolicyResolver
{
    public static async Task<(UrlChangeCredentialPolicy Policy, Guid? ActorUserId)> ResolveAsync(
        OutboundAuthType authType,
        string? credential,
        ClaimsPrincipal user,
        AppDbContext dbContext,
        CancellationToken cancellationToken)
    {
        if (authType != OutboundAuthType.None && string.IsNullOrWhiteSpace(credential) &&
            await CurrentUser.FindAdminAsync(user, dbContext, cancellationToken) is { } admin)
        {
            return (UrlChangeCredentialPolicy.Keep, admin.Id);
        }

        return (UrlChangeCredentialPolicy.Require, null);
    }
}
