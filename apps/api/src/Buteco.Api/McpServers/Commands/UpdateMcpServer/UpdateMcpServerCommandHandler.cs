using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.McpServers.Security;
using Buteco.Api.OutboundAuth;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.McpServers.Commands.UpdateMcpServer;

public sealed partial class UpdateMcpServerCommandHandler(
    AppDbContext dbContext,
    IMcpCredentialCipher credentialCipher,
    ILogger<UpdateMcpServerCommandHandler> logger)
    : ICommandHandler<UpdateMcpServerCommand, UpdateMcpServerResult>
{
    public async ValueTask<UpdateMcpServerResult> Handle(UpdateMcpServerCommand command, CancellationToken cancellationToken)
    {
        var mcpServer = await dbContext.McpServers
            .FirstOrDefaultAsync(mcpServer => mcpServer.Id == command.Id, cancellationToken);

        if (mcpServer is null)
        {
            return UpdateMcpServerResult.NotFound();
        }

        // Limpa a credencial persistida quando o AuthType muda ou vai para None
        // (D4 da change mcp-autenticacao-header-customizado, que estende a
        // Decision 6 de backend-mcp-catalogo-vinculo — ver McpServer.UpdateDetails).
        // Também limpa quando o tipo é mantido e a URL muda (change
        // mcp-edicao-servidor-url, D3), salvo com a política Keep, que o endpoint só
        // dá ao Admin pelo papel gravado (change mcp-url-credencial-por-papel, D1). O
        // motivo escolhe a mensagem do 400 e decide a linha de log.
        var previousUrl = mcpServer.Url;
        var previousTokenUrl = mcpServer.OAuthTokenUrl;
        var previousClientId = mcpServer.OAuthClientId;
        var credentialInformed = command.AuthType != OutboundAuthType.None && !string.IsNullOrWhiteSpace(command.Credential);
        var clearReason = mcpServer.UpdateDetails(
            command.Name,
            command.Description,
            command.Url,
            command.AuthType,
            command.AuthHeaderName,
            keepCredentialWhenUrlChanges: command.CredentialOnUrlChange == UrlChangeCredentialPolicy.Keep,
            oauth: command.OAuth);

        if (credentialInformed)
        {
            mcpServer.SetEncryptedCredential(credentialCipher.Encrypt(command.Credential!));
        }

        if (mcpServer.AuthType != OutboundAuthType.None && mcpServer.EncryptedCredential is null)
        {
            return UpdateMcpServerResult.CredentialMissing(
                clearReason == CredentialClearReason.UrlChanged
                    ? MissingCredentialReason.UrlChanged
                    : MissingCredentialReason.Missing);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        // A credencial salva passou a ser usada numa URL para a qual não foi informada
        // (D6): quem, quando (o instante do log) e a origem anterior e a nova. Nunca o
        // caminho nem a query, que podem trazer segredo do serviço (V7), nem a credencial.
        //
        // Uma linha só por troca mantida: no tipo OAuth, o evento próprio, com os três campos de
        // destino (change mcp-autenticacao-oauth-client-credentials, D-1); nos outros tipos, o da
        // #324, sem mudança.
        if (clearReason == CredentialClearReason.UrlChangedKept && !credentialInformed)
        {
            if (mcpServer.AuthType == OutboundAuthType.OAuthClientCredentials)
            {
                LogOAuthTargetChangedSecretKept(logger, mcpServer.Id, command.ActorUserId, DescribeOAuthChanges(previousUrl, previousTokenUrl, previousClientId, mcpServer));
            }
            else
            {
                LogUrlChangedCredentialKept(logger, mcpServer.Id, command.ActorUserId, OriginOf(previousUrl), OriginOf(mcpServer.Url));
            }
        }

        return UpdateMcpServerResult.Success(McpServerResponse.FromEntity(mcpServer));
    }

    // A Url gravada passou pela validação de formato (absoluta http ou https); uma linha
    // antiga fora do formato não tem origem a registrar.
    private static string OriginOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : "(Url fora do formato)";

    // Para cada campo que mudou, de qual para qual: as duas URLs pela origem, o client id inteiro
    // (é configuração devolvida pela API, D4). Nunca o caminho, a query nem o secret.
    private static string DescribeOAuthChanges(string previousUrl, string? previousTokenUrl, string? previousClientId, McpServer current)
    {
        var changes = new List<string>();
        if (OutboundCredentialBinding.Differs(previousUrl, current.Url))
        {
            changes.Add($"Url de {OriginOf(previousUrl)} para {OriginOf(current.Url)}");
        }

        if (OutboundCredentialBinding.Differs(previousTokenUrl, current.OAuthTokenUrl))
        {
            changes.Add($"URL de token de {OriginOf(previousTokenUrl)} para {OriginOf(current.OAuthTokenUrl)}");
        }

        if (OutboundCredentialBinding.Differs(previousClientId, current.OAuthClientId))
        {
            changes.Add($"client id de {previousClientId} para {current.OAuthClientId}");
        }

        return string.Join("; ", changes);
    }

    [LoggerMessage(
        EventId = 3240,
        EventName = "McpServerUrlChangedCredentialKept",
        Level = LogLevel.Information,
        Message = "Servidor MCP {McpServerId}: a Url mudou de {PreviousOrigin} para {NewOrigin} e a credencial salva foi mantida, pelo Admin {UserId}.")]
    private static partial void LogUrlChangedCredentialKept(ILogger logger, Guid mcpServerId, Guid? userId, string previousOrigin, string newOrigin);

    [LoggerMessage(
        EventId = 3241,
        EventName = "McpServerOAuthTargetChangedSecretKept",
        Level = LogLevel.Information,
        Message = "Servidor MCP {McpServerId}: o client secret salvo foi mantido com a troca de {Changes}, pelo Admin {UserId}.")]
    private static partial void LogOAuthTargetChangedSecretKept(ILogger logger, Guid mcpServerId, Guid? userId, string changes);
}
