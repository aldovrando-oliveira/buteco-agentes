using Buteco.OutboundDestinations;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.Mcp.OAuth;
using Buteco.Workers.OutboundAuth;
using Buteco.Workers.Mcp.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace Buteco.Workers.Mcp;

public sealed partial class McpToolSetResolver(
    IMcpCredentialCipher credentialCipher,
    McpTransportFactory transportFactory,
    ILogger<McpToolSetResolver> logger) : IMcpToolSetResolver
{
    // Separador de prefixo (design.md, Decision 3) — aplicado
    // incondicionalmente a toda tool resolvida, não só quando uma colisão é
    // detectada entre servidores diferentes vinculados ao mesmo agente.
    private const string ToolNameSeparator = "__";

    // Bug em produção: McpServer.Name é texto livre (sem validação de
    // formato em apps/api) e alimentava sem sanitização o nome exposto ao
    // LLM via WithName — um nome como "Zendesk MCP" (com espaço) violava a
    // regra de nome de function declaration do Gemini (que o documento de
    // descoberta oficial declara como "a-z, A-Z, 0-9, or contain underscores,
    // colons, dots, and dashes, with a maximum length of 128" — a âncora de
    // caractere inicial que este comentário afirmava antes NÃO está na fonte
    // primária, ver V4 do design.md da change dedupe-global-nome-de-tool) e a
    // chamada falhava 100% das vezes para qualquer McpServer com caractere fora
    // desse conjunto no nome. O resolver não sabe qual provedor o agente usa
    // (Decision 7 do design.md da change backend-multi-provedor-llm resolve o
    // IChatClient só depois, em ChatClientResolver), então o nome sanitizado
    // precisa satisfazer o limite mais apertado entre os provedores suportados —
    // 64 caracteres e [a-zA-Z0-9_-], verificado em fonte primária apenas para
    // OpenAI (Chat Completions) e Gemini; o Anthropic não publica o seu (ver o
    // comentário de ToolNameSanitizer.MaxToolNameLength e R8). Sanitização em
    // ToolNameSanitizer, reaproveitada também pela resolução de tools de
    // delegação (ver design.md da change apps-workers-delegacao-execucao,
    // Decision 9).

    public async Task<McpToolSet> ResolveAsync(AppDbContext dbContext, Guid agentId, CancellationToken cancellationToken)
    {
        // orderby explícito (design.md da change dedupe-global-nome-de-tool,
        // Decisão 8): sem ele a ordem era a que o Postgres devolvesse, e com
        // ela mudava qual tool mantém o nome-base num desempate de dedupe — o
        // conjunto de nomes deixava de ser estável entre execuções. Por
        // McpServerId, e não por Name, porque o nome é editável: renomear um
        // servidor não deve reordenar o conjunto.
        var bindings = await (
            from binding in dbContext.AgentMcpServers.AsNoTracking()
            join server in dbContext.McpServers.AsNoTracking() on binding.McpServerId equals server.Id
            where binding.AgentId == agentId && server.IsActive
            orderby binding.McpServerId
            select new { binding.AllowedTools, Server = server }
        ).ToListAsync(cancellationToken);

        var tools = new List<AITool>();
        var connections = new List<(McpClient Client, HttpClientTransport Transport)>();

        foreach (var binding in bindings)
        {
            var server = binding.Server;

            // Tipo de autenticação que esta versão não conhece (D5 da change
            // mcp-autenticacao-header-customizado): o conversor de AppDbContext o
            // materializa como null em vez de lançar. Sai do conjunto SEM decifrar a
            // credencial e SEM conectar — não há como montar a autenticação.
            if (server.AuthType is not { } authType)
            {
                logger.LogWarning(
                    "O McpServer {McpServerId} ({McpServerName}) tem um tipo de autenticação que esta versão de apps/workers não conhece — excluído do conjunto de tools desta execução.",
                    server.Id,
                    server.Name);
                continue;
            }

            // Nome de header que o .NET recusa (D3): o SDK lançaria
            // InvalidOperationException com o VALOR do header — a credencial
            // decifrada — na mensagem (CopyAdditionalHeaders, decompilado, V2), e o
            // LogWarning(exception, ...) do catch abaixo a gravaria no log. apps/api
            // valida o nome no cadastro; esta reconferência cobre a linha que não
            // passou por lá (SQL direto, validação regredida). Só a regra que fecha
            // o vazamento é reconferida: a lista de reservados vive em apps/api. E
            // a exceção NÃO é passada ao logger.
            if (authType == McpServerAuthType.CustomHeader && !IsAcceptedAsRequestHeader(server.AuthHeaderName))
            {
                logger.LogWarning(
                    "O McpServer {McpServerId} ({McpServerName}) tem um nome de header ('{AuthHeaderName}') que não pode ser usado em uma requisição — excluído do conjunto de tools desta execução.",
                    server.Id,
                    server.Name,
                    server.AuthHeaderName);
                continue;
            }

            // Formato da URL (#317; change mcp-destino-das-requisicoes, D1): reconferido para a
            // linha salva antes da regra. Sem conexão.
            // Linha salva antes da regra: aparada na leitura (D15).
            var serverUrl = McpUrlRules.TrimEdges(server.Url);
            if (!McpUrlRules.IsAccepted(serverUrl))
            {
                logger.LogWarning(
                    "O McpServer {McpServerId} ({McpServerName}) tem uma Url que não é http ou https válida, sem usuário e senha — excluído do conjunto de tools desta execução.",
                    server.Id,
                    server.Name);
                continue;
            }

            // A configuração OAuth salva (change mcp-autenticacao-oauth-client-credentials, D7):
            // reconferida antes de qualquer pedido, FORA do try, como o nome de header. Nomeia o
            // campo, nunca o valor.
            OAuthClientCredentialsConfiguration? oauth = null;
            OAuthTarget? oauthTarget = null;
            if (authType == McpServerAuthType.OAuthClientCredentials)
            {
                if (SavedOAuthProblem(server) is { } field)
                {
                    logger.LogWarning(
                        "O McpServer {McpServerId} ({McpServerName}) tem uma configuração OAuth salva que não pode ser usada ({Field}) — excluído do conjunto de tools desta execução. Nenhum pedido de token foi feito.",
                        server.Id,
                        server.Name,
                        field);
                    continue;
                }

                oauth = new OAuthClientCredentialsConfiguration(
                    serverUrl,
                    McpUrlRules.TrimEdges(server.OAuthTokenUrl),
                    server.OAuthClientId!,
                    server.OAuthScope,
                    server.OAuthClientAuthMethod!.Value,
                    server.OAuthAudience,
                    server.OAuthSendResource ?? true);
                oauthTarget = McpOAuthTargets.From(server, oauth);
            }

            McpClient client;
            HttpClientTransport transport;
            try
            {
                // Só McpServer com AuthType != None tem EncryptedCredential
                // (invariante garantida por apps/api, ver McpServer.UpdateDetails) —
                // o operador nulo-tolerante documenta essa garantia.
                var credential = authType == McpServerAuthType.None
                    ? null
                    : credentialCipher.Decrypt(server.EncryptedCredential!);

                // A credencial que vai num header (BearerToken e CustomHeader), reconferida
                // logo depois de decifrar e ANTES de montar o transporte (#167; change
                // mcp-credencial-valor-validado, D2 e D4). Sem isso, um CR/LF salvo antes da regra
                // de entrada, ou por SQL direto, sai cru no header: o SDK copia os
                // AdditionalHeaders com TryAddWithoutValidation. O servidor sai do conjunto, a
                // resolução segue para os demais e a execução do agente continua (convenção 4).
                //
                // NÃO LANÇA: um throw cairia no catch abaixo, que classifica a exceção, e é o
                // desvio que a convenção 4 descreve. O log leva só o servidor e o motivo, nunca o
                // valor nem exceção. Espaço nas pontas não é reconferido: não injeta nada, e
                // recusá-lo derrubaria um servidor que funciona hoje.
                if (authType is McpServerAuthType.BearerToken or McpServerAuthType.CustomHeader
                    && credential is not null
                    && !HasOnlyHeaderSafeCharacters(credential))
                {
                    LogSavedCredentialRejected(logger, server.Id, authType, SavedCredentialInvalidReason);
                    continue;
                }

                // No tipo OAuth, o pedido de token acontece na primeira requisição do CreateAsync,
                // dentro deste try (D11, convenção 4).
                transport = oauthTarget is not null
                    ? transportFactory.BuildOAuthTransport(oauthTarget, serverUrl, credential!, $"mcp-tool-execution-{server.Id:N}")
                    : transportFactory.BuildTransport(serverUrl, authType, credential, server.AuthHeaderName, $"mcp-tool-execution-{server.Id:N}");
                client = await McpClient.CreateAsync(transport, McpTransportFactory.BuildClientOptions(), cancellationToken: cancellationToken);
            }
            catch (Exception exception) when (!IsShutdownCancellation(exception, cancellationToken))
            {
                if (oauth is not null)
                {
                    LogOAuthFailure("Não foi possível conectar ao McpServer", server, oauth, exception, cancellationToken);
                    continue;
                }

                // Degradação por servidor (design.md, Decision 5): host
                // inalcançável, timeout, handshake falho, ou credencial que
                // não decifra com a chave atualmente configurada — o
                // servidor fica de fora do conjunto desta execução, a
                // resolução continua para os demais vinculados.
                //
                // Sem a exceção no log (D11; #318): a mensagem dela traz o corpo da resposta
                // do servidor (V2). Fica o diagnóstico: motivo, tipo, status e categoria.
                var failure = McpFailureClassifier.Classify(exception, cancellationToken);
                logger.LogWarning(
                    "Não foi possível conectar ao McpServer {McpServerId} ({McpServerName}) — excluído do conjunto de tools desta execução. Motivo {Reason}, exceção {ExceptionType}, status {Status}, rede {NetworkCategory}, destino {DestinationCategory}.",
                    server.Id,
                    server.Name,
                    failure.Reason,
                    failure.ExceptionType,
                    failure.Status,
                    failure.NetworkCategory,
                    failure.DestinationCategory);
                continue;
            }

            // Registrado antes de tools/list para que o McpToolSet feche
            // esta conexão no dispose mesmo se a listagem abaixo falhar.
            connections.Add((client, transport));

            try
            {
                var discoveredTools = await client.ListToolsAsync(cancellationToken: cancellationToken);
                var allowedToolNames = new HashSet<string>(binding.AllowedTools);

                foreach (var tool in discoveredTools)
                {
                    // Interseção entre tools/list e AllowedTools — tool
                    // removida do servidor desde o vínculo (drift) ou
                    // AllowedTools vazio caem naturalmente daqui, sem
                    // tratamento especial (design.md, Decision 2).
                    if (allowedToolNames.Contains(tool.Name))
                    {
                        tools.Add(tool.WithName(BuildSafeToolName(server.Name, tool.Name)));
                    }
                }
            }
            catch (Exception exception) when (!IsShutdownCancellation(exception, cancellationToken))
            {
                if (oauth is not null)
                {
                    LogOAuthFailure("Não foi possível listar as tools do McpServer", server, oauth, exception, cancellationToken);
                    continue;
                }

                var failure = McpFailureClassifier.Classify(exception, cancellationToken);
                logger.LogWarning(
                    "Não foi possível listar as tools do McpServer {McpServerId} ({McpServerName}) — excluído do conjunto de tools desta execução. Motivo {Reason}, exceção {ExceptionType}, status {Status}, rede {NetworkCategory}, destino {DestinationCategory}.",
                    server.Id,
                    server.Name,
                    failure.Reason,
                    failure.ExceptionType,
                    failure.Status,
                    failure.NetworkCategory,
                    failure.DestinationCategory);
            }
        }

        return new McpToolSet(tools, connections);
    }

    // CANCELAMENTO NÃO É SÓ PARADA. O ConnectTimeout do SocketsHttpHandler chega
    // como TaskCanceledException (⊃ TimeoutException "A connection could not be
    // established within the configured ConnectTimeout"), com o token da execução
    // INTACTO. Um filtro `exception is not OperationCanceledException` deixava esse
    // timeout escapar da degradação por servidor: o servidor inalcançável derrubava
    // a TASK em vez de sair do conjunto. Medido no guarda
    // ResolveAsync_ServerWhoseConnectionNeverCompletes_IsExcludedWithinTheConnectTimeout,
    // que reprovou por exceção com o timeout aplicado e este filtro ausente
    // (change timeout-de-conexao-saida-workers, D4).
    //
    // Só é parada quando o token DESTA execução foi cancelado — a mesma regra de
    // AgentExecutionService.IsShutdownCancellation.
    // O motivo do evento, com o mesmo nome do McpConnectionTestFailureReason do apps/api, para a
    // busca da homologação ser uma só nos dois apps (change mcp-credencial-valor-validado, D4 e
    // D10). O apps/workers não tem o enum: é texto.
    private const string SavedCredentialInvalidReason = "SavedCredentialInvalid";

    // Só ASCII visível ou espaço (0x20–0x7E). Mesmo critério de
    // McpAuthHeaderRules.HasOnlyHeaderSafeCharacters em apps/api — replicado, não compartilhado
    // (isolamento entre apps; a extração é da #341).
    private static bool HasOnlyHeaderSafeCharacters(string value) =>
        !value.Any(character => character is < ' ' or > '~');

    // O PRIMEIRO [LoggerMessage] do apps/workers, que até aqui só usa LogWarning direto (change
    // mcp-credencial-valor-validado, D4): o EventName fixo é a chave que a homologação procura
    // nos logs dos dois apps (D10), e o texto livre de uma mensagem não é contrato. O nome do
    // evento é o mesmo do apps/api; o EventId é deste app.
    [LoggerMessage(
        EventId = 5100,
        EventName = "McpServerSavedCredentialRejected",
        Level = LogLevel.Warning,
        Message = "Servidor MCP {McpServerId}: a credencial salva do tipo {AuthType} não foi enviada, e o servidor ficou fora do conjunto de tools desta execução. Motivo {Reason}. Nenhuma requisição foi feita.")]
    private static partial void LogSavedCredentialRejected(ILogger logger, Guid mcpServerId, McpServerAuthType authType, string reason);

    // A MESMA chamada que o SDK faz com cada header adicional
    // (TryAddWithoutValidation), com valor fictício: quando ela devolve false, o
    // SDK lança com o valor real na mensagem. Mesmo critério de
    // McpAuthHeaderRules.IsAcceptedAsRequestHeader em apps/api — replicado, não
    // compartilhado (isolamento entre apps; são três linhas).
    private static bool IsAcceptedAsRequestHeader(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        using var probe = new HttpRequestMessage();
        return probe.Headers.TryAddWithoutValidation(name, "x");
    }

    // O log de um servidor OAuthClientCredentials excluído (D10, D11 e D12): id, nome, motivo, host
    // da URL de token, tipo da exceção, status e categoria de rede. Nunca a exceção nem a mensagem
    // dela (o corpo da resposta pode trazer o token, V5), nem o endereço resolvido, nem a
    // error_description. A falha do token chega como OAuthTokenException, com o motivo do D12 (o
    // TokenEndpointBlocked é dela, e não o DestinationBlocked do servidor MCP); o 401 e o 403 do
    // servidor MCP ao token obtido são AccessTokenRejected.
    private void LogOAuthFailure(string what, McpServer server, OAuthClientCredentialsConfiguration oauth, Exception exception, CancellationToken cancellationToken)
    {
        var tokenHost = new Uri(oauth.TokenUrl, UriKind.Absolute).Authority;
        string reason;
        int? status;
        string? network;
        string exceptionType;
        if (FindTokenException(exception) is { } tokenFailure)
        {
            reason = tokenFailure.Reason;
            status = tokenFailure.TokenStatus;
            network = tokenFailure.NetworkCategory;
            exceptionType = nameof(OAuthTokenException);
        }
        else
        {
            var failure = McpFailureClassifier.Classify(exception, cancellationToken);
            reason = failure.Reason == "CredentialRejected" ? "AccessTokenRejected" : failure.Reason;
            status = failure.Status;
            network = failure.NetworkCategory ?? failure.DestinationCategory;
            exceptionType = failure.ExceptionType;
        }

        logger.LogWarning(
            what + " {McpServerId} ({McpServerName}) — excluído do conjunto de tools desta execução. Motivo {Reason}, URL de token em {TokenHost}, exceção {ExceptionType}, status {Status}, rede {NetworkCategory}.",
            server.Id,
            server.Name,
            reason,
            tokenHost,
            exceptionType,
            status,
            network);
    }

    private static OAuthTokenException? FindTokenException(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is OAuthTokenException tokenException)
            {
                return tokenException;
            }
        }

        return null;
    }

    // A revalidação da linha salva (D7): URL de token absoluta https, sem userinfo e sem
    // fragmento; client id presente; método conhecido. Cópia da regra de apps/api (D14).
    private static string? SavedOAuthProblem(McpServer server)
    {
        var tokenUrl = McpUrlRules.TrimEdges(server.OAuthTokenUrl);
        if (string.IsNullOrEmpty(tokenUrl)
            || !Uri.TryCreate(tokenUrl, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || tokenUrl.Contains('#'))
        {
            return "oauthTokenUrl";
        }

        if (string.IsNullOrEmpty(server.OAuthClientId))
        {
            return "oauthClientId";
        }

        return server.OAuthClientAuthMethod is { } method && Enum.IsDefined(method) ? null : "oauthClientAuthMethod";
    }

    private static bool IsShutdownCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && cancellationToken.IsCancellationRequested;

    private static string BuildSafeToolName(string serverName, string toolName) =>
        ToolNameSanitizer.Sanitize($"{serverName}{ToolNameSeparator}{toolName}");
}
