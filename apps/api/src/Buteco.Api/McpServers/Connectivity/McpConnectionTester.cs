using Buteco.OutboundDestinations;
using System.Net;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.OutboundAuth;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace Buteco.Api.McpServers.Connectivity;

/// <summary>
/// Usa o SDK oficial (<c>ModelContextProtocol.Core</c>) para conectar de
/// verdade a um servidor MCP remoto e validar a configuração via o
/// handshake <c>initialize</c>. O <see cref="HttpClient"/> usado vem de
/// <see cref="IHttpClientFactory"/> (cliente nomeado "McpConnectionTester")
/// especificamente para que testes possam substituir o
/// <see cref="HttpMessageHandler"/> primário sem rede real, mesmo espírito
/// do spy de <c>ITaskJobPublisher</c> já usado no projeto.
/// </summary>
public sealed partial class McpConnectionTester(IHttpClientFactory httpClientFactory, OAuthTokenClient tokenClient, ILogger<McpConnectionTester> logger) : IMcpConnectionTester
{
    public const string HttpClientName = "McpConnectionTester";

    public const string UnknownTestMessage = "Falha inesperada ao testar o servidor MCP.";
    public const string UnknownDiscoveryMessage = "Falha inesperada ao listar as tools do servidor MCP.";

    public const string SavedCredentialInvalidMessage =
        "A credencial salva para este servidor tem um caractere que não pode ser enviado numa requisição. Edite o servidor e informe a credencial de novo. Nenhuma requisição foi feita.";

    // Nenhum resultado traz exception.Message: o texto é fixo por situação (design.md da
    // change mcp-destino-das-requisicoes, D8), e a classificação vive em
    // McpFailureClassification. O transporte é montado DENTRO do try: uma URL salva que não
    // é URI absoluta lançava UriFormatException fora dele e virava 500 (#317, V1).
    public async Task<McpConnectionTestResult> TestAsync(string url, OutboundAuthConfiguration auth, CancellationToken cancellationToken)
    {
        if (RejectedCustomHeaderMessage(auth.AuthType, auth.AuthHeaderName) is { } rejection)
        {
            return McpConnectionTestResult.Failed(McpConnectionTestFailureReason.Unknown, rejection);
        }

        if (RejectsSavedCredential(auth))
        {
            return McpConnectionTestResult.Failed(McpConnectionTestFailureReason.SavedCredentialInvalid, SavedCredentialInvalidMessage);
        }

        // Linha salva antes da regra: aparada na leitura (D15), com o formato reconferido
        // sobre o valor aparado.
        url = McpUrlRules.TrimEdges(url);
        if (!McpUrlRules.IsAccepted(url))
        {
            return McpConnectionTestResult.Failed(McpConnectionTestFailureReason.Unknown, McpFailureClassification.InvalidSavedUrlMessage);
        }

        var token = await ObtainTokenAsync(url, auth, cancellationToken);
        if (token is { Succeeded: false })
        {
            return McpConnectionTestResult.Failed(token.FailureReason!.Value, token.Message!);
        }

        try
        {
            await using var transport = BuildTransport(url, auth, token?.AccessToken);
            await using var client = await McpClient.CreateAsync(transport, BuildClientOptions(), cancellationToken: cancellationToken);
            return McpConnectionTestResult.Successful();
        }
        catch (Exception exception)
        {
            var (reason, message) = Classify(exception, UnknownTestMessage, cancellationToken, token?.AccessToken);
            return McpConnectionTestResult.Failed(reason, message);
        }
    }

    public async Task<McpToolDiscoveryResult> ListToolsAsync(string url, OutboundAuthConfiguration auth, CancellationToken cancellationToken)
    {
        if (RejectedCustomHeaderMessage(auth.AuthType, auth.AuthHeaderName) is { } rejection)
        {
            return McpToolDiscoveryResult.Failed(McpConnectionTestFailureReason.Unknown, rejection);
        }

        if (RejectsSavedCredential(auth))
        {
            return McpToolDiscoveryResult.Failed(McpConnectionTestFailureReason.SavedCredentialInvalid, SavedCredentialInvalidMessage);
        }

        // Linha salva antes da regra: aparada na leitura (D15), com o formato reconferido
        // sobre o valor aparado.
        url = McpUrlRules.TrimEdges(url);
        if (!McpUrlRules.IsAccepted(url))
        {
            return McpToolDiscoveryResult.Failed(McpConnectionTestFailureReason.Unknown, McpFailureClassification.InvalidSavedUrlMessage);
        }

        var token = await ObtainTokenAsync(url, auth, cancellationToken);
        if (token is { Succeeded: false })
        {
            return McpToolDiscoveryResult.Failed(token.FailureReason!.Value, token.Message!);
        }

        var handshakeAccepted = false;
        try
        {
            await using var transport = BuildTransport(url, auth, token?.AccessToken);
            await using var client = await McpClient.CreateAsync(transport, BuildClientOptions(), cancellationToken: cancellationToken);
            handshakeAccepted = true;
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);

            return McpToolDiscoveryResult.Successful(tools
                .Select(tool => new McpToolDescriptor(tool.Name, tool.Description ?? string.Empty))
                .ToList());
        }
        catch (Exception exception)
        {
            var (reason, message) = Classify(exception, UnknownDiscoveryMessage, cancellationToken, token?.AccessToken, handshakeAccepted);
            return McpToolDiscoveryResult.Failed(reason, message);
        }
    }

    // O tipo OAuthClientCredentials (change mcp-autenticacao-oauth-client-credentials, D5, D7 e D9):
    // revalida a linha antes de qualquer pedido, e pede um token NOVO a cada conexão, sem cache.
    // Com outro tipo, nada a fazer (null). A revalidação sai como um resultado de falha Unknown,
    // que nomeia o campo e não o valor.
    private async Task<McpTokenOutcome?> ObtainTokenAsync(string url, OutboundAuthConfiguration auth, CancellationToken cancellationToken)
    {
        if (auth.AuthType != OutboundAuthType.OAuthClientCredentials)
        {
            return null;
        }

        if (OAuthClientCredentialsRules.SavedConfigurationProblem(auth.OAuthTokenUrl, auth.OAuthClientId, auth.OAuthClientAuthMethod) is { } field)
        {
            return McpTokenOutcome.Failed(McpConnectionTestFailureReason.Unknown, OAuthClientCredentialsRules.SavedConfigurationMessage(field));
        }

        var configuration = new OAuthClientCredentialsConfiguration(
            url,
            McpUrlRules.TrimEdges(auth.OAuthTokenUrl),
            auth.OAuthClientId!,
            auth.OAuthScope,
            auth.OAuthClientAuthMethod!.Value,
            auth.OAuthAudience,
            auth.OAuthSendResource ?? true);
        // O cliente saiu do MCP (change catalogo-de-ferramentas, D5): o caller do MCP mantém o client
        // "McpOAuthToken" e o fecho das mensagens; o motivo volta ao enum do MCP por nome.
        var result = await tokenClient.RequestAsync(configuration, auth.Credential ?? string.Empty, McpOAuthTokenCaller.Instance, cancellationToken);
        return result.Succeeded
            ? new McpTokenOutcome(result.AccessToken, null, null)
            : McpTokenOutcome.Failed(McpOAuthTokenCaller.ToMcp(result.FailureReason!.Value), result.Message!);
    }

    // O token, ou a falha já no vocabulário do MCP (o Unknown da linha salva incompleta não é motivo
    // do cliente de token).
    private sealed record McpTokenOutcome(string? AccessToken, McpConnectionTestFailureReason? FailureReason, string? Message)
    {
        public bool Succeeded => AccessToken is not null;

        public static McpTokenOutcome Failed(McpConnectionTestFailureReason reason, string message) => new(null, reason, message);
    }

    // A classificação do S2, com duas regras do tipo OAuth (D10 e D12): 401 e 403 do servidor MCP
    // ao token obtido são AccessTokenRejected, e toda mensagem passa pela substituição do token.
    private static (McpConnectionTestFailureReason Reason, string Message) Classify(Exception exception, string unknownMessage, CancellationToken cancellationToken, string? accessToken, bool handshakeAccepted = false)
    {
        if (accessToken is not null && DestinationBlockedException.FindIn(exception) is null
            && exception is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden } rejected)
        {
            return (McpConnectionTestFailureReason.AccessTokenRejected, $"O servidor MCP recusou o token obtido (HTTP {(int)rejected.StatusCode!.Value}).");
        }

        var (reason, message) = McpFailureClassification.Classify(exception, unknownMessage, cancellationToken, handshakeAccepted);
        return (reason, OAuthRedaction.Redact(message, accessToken)!);
    }

    // Checagem da regra 2 do D3 (change mcp-autenticacao-header-customizado)
    // ANTES de montar o transporte. Um nome que o .NET recusa como header de
    // requisição faz o SDK lançar InvalidOperationException com o VALOR do
    // header na mensagem (CopyAdditionalHeaders, decompilado — V2), e os catch
    // acima repassam exception.Message na resposta HTTP (V3).
    //
    // A validação de entrada de McpServerEndpoints não alcança três caminhos que
    // conectam a partir da LINHA SALVA (V9): o re-teste (POST
    // /mcp-servers/{id}/test), a descoberta de tools (GET
    // /mcp-servers/{id}/tools) e o PUT /agents/{id}/mcp-servers, que põe a
    // mensagem no `detail` de um 502. Uma linha gravada por SQL direto, ou por
    // uma validação regredida, chegaria aqui com o segredo. Esta checagem é o
    // único ponto por onde os três passam.
    //
    // Motivo Unknown, e não um motivo novo: o estado só se alcança fora da
    // validação, e um motivo novo seria contrato novo com o frontend, cujo
    // Record exaustivo de explicações sairia `undefined` (V10, D3). A mensagem
    // cita o nome (configuração) e nunca o valor.
    private static string? RejectedCustomHeaderMessage(OutboundAuthType authType, string? authHeaderName) =>
        authType == OutboundAuthType.CustomHeader && !OutboundAuthHeaderRules.IsAcceptedAsRequestHeader(authHeaderName)
            ? $"O nome de header salvo para este servidor ('{authHeaderName}') não pode ser usado em uma requisição. Edite o servidor e informe outro nome de header. Nenhuma requisição foi feita."
            : null;

    // A credencial que vai num header (BearerToken e CustomHeader), reconferida ANTES de montar o
    // transporte (#167; change mcp-credencial-valor-validado, D2 e D3). A entrada nova já é
    // recusada com 400 no endpoint; esta checagem cobre a linha salva antes da regra, ou por SQL
    // direto, nos três caminhos que conectam a partir dela (re-teste, descoberta de tools e
    // vínculo de agente), que passam todos por aqui. Sem ela, um CR/LF salvo sai cru no header
    // (o SDK copia com TryAddWithoutValidation, V3).
    //
    // Só o conjunto de caracteres: espaço nas pontas não injeta nada, e recusá-lo derrubaria um
    // servidor que funciona hoje. O OAuth fica de fora: o secret não vai em header, e o
    // access_token é conferido pelo OAuthTokenClient (V1).
    //
    // O evento registra o servidor, o tipo e o motivo, nunca o valor nem o nome do servidor: é a
    // chave que a homologação procura nos logs (D10).
    private bool RejectsSavedCredential(OutboundAuthConfiguration auth)
    {
        if (auth.AuthType is not (OutboundAuthType.BearerToken or OutboundAuthType.CustomHeader)
            || auth.Credential is null
            || OutboundAuthHeaderRules.HasOnlyHeaderSafeCharacters(auth.Credential))
        {
            return false;
        }

        LogSavedCredentialRejected(logger, auth.TargetId, auth.AuthType, nameof(McpConnectionTestFailureReason.SavedCredentialInvalid));
        return true;
    }

    [LoggerMessage(
        EventId = 3242,
        EventName = "McpServerSavedCredentialRejected",
        Level = LogLevel.Warning,
        Message = "Servidor MCP {McpServerId}: a credencial salva do tipo {AuthType} não foi enviada. Motivo {Reason}. Nenhuma requisição foi feita.")]
    private static partial void LogSavedCredentialRejected(ILogger logger, Guid? mcpServerId, OutboundAuthType authType, string reason);

    // Construção do transporte compartilhada entre TestAsync e ListToolsAsync
    // (Decision 3 do design.md da change backend-mcp-selecao-tools) — evita
    // duas implementações paralelas da mesma lógica de conexão MCP.
    //
    // DUPLICAÇÃO REGISTRADA, NÃO EXTRAÍDA (D6 da change
    // mcp-autenticacao-header-customizado): a montagem do header de
    // autenticação abaixo é a mesma de McpTransportFactory.BuildTransport em
    // apps/workers, e com o CustomHeader passou de um tipo para dois. Não vai
    // para libs/: os dois lados têm diferenças deliberadas (OwnsSession = false
    // só aqui; HttpClient nomeado com PooledConnectionLifetime só lá), e a #161
    // (OAuth client credentials) muda a forma da montagem — o token passa a ser
    // obtido e renovado. Gatilho para reavaliar: a #161 entregar a terceira
    // variante.
    private HttpClientTransport BuildTransport(string url, OutboundAuthConfiguration auth, string? accessToken)
    {
        var transportOptions = new HttpClientTransportOptions
        {
            Endpoint = new Uri(url),
            Name = "mcp-connection-test",
            // Teste pontual: não precisa do stream GET não solicitado nem de
            // encerrar sessão no dispose (evita uma requisição DELETE extra
            // que não importa para o resultado do teste/descoberta).
            EnableStandaloneGetStream = false,
            OwnsSession = false,
        };

        transportOptions.AdditionalHeaders = OutboundAuthHeaders.For(auth, accessToken);

        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        return new HttpClientTransport(transportOptions, httpClient, ownsHttpClient: false);
    }

    // Bug em produção: fixar McpClientOptions.ProtocolVersion (ex.:
    // "2025-11-25") faz o SDK pedir exatamente essa versão e recusar
    // downgrade — documentado pelo próprio SDK: "the client requests
    // exactly this version and refuses to downgrade below it, throwing an
    // McpException instead of falling back". Servidores MCP reais e
    // amplamente usados ainda falam revisões mais antigas (ex.:
    // "2025-06-18"), então fixar qualquer versão única rejeita, na prática,
    // qualquer servidor de terceiros que não fale exatamente essa versão —
    // inviável para testar/conectar a um McpServer arbitrário cuja versão
    // de protocolo não se controla. Deixar ProtocolVersion nulo (default)
    // habilita o fallback automático do próprio SDK: sonda com
    // `server/discover` (revisão mais nova) e cai para o handshake
    // `initialize` clássico, negociando a versão que o servidor de fato
    // oferece, em vez de falhar.
    private static McpClientOptions BuildClientOptions() => new();
}
