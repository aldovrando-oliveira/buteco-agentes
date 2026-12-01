using Buteco.Workers.Http;
using Buteco.Workers.Mcp.Entities;
using Buteco.Workers.Mcp.OAuth;
using Buteco.OutboundDestinations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;

namespace Buteco.Workers.Mcp;

/// <summary>
/// Constrói o transporte MCP usado para conectar de verdade a um servidor
/// remoto — mesmo padrão de <c>McpConnectionTester.BuildTransport</c> em
/// <c>apps/api</c> (não reaproveitado, replicado — isolamento entre apps, ver
/// design.md, Estrutura de pastas proposta). Diferente de lá, não força
/// <c>OwnsSession = false</c>: aqui a conexão é uma sessão MCP de verdade,
/// que precisa encerrar corretamente (`McpToolSet.DisposeAsync`), não um
/// teste pontual descartado na mesma chamada. <c>EnableStandaloneGetStream</c>
/// continua desativado (mesmo valor de <c>apps/api</c>): esta change não
/// implementa nenhum fluxo que dependa de mensagens iniciadas pelo servidor
/// (sampling, elicitation, notificações), só chamada de tool por
/// requisição/resposta.
/// <para>
/// O tipo OAuthClientCredentials (change mcp-autenticacao-oauth-client-credentials, D5): um
/// <c>HttpClient</c> por servidor, sobre o handler do client nomeado, embrulhado pelo
/// <c>McpOAuthBearerHandler</c> daquele servidor, com <c>ownsHttpClient: true</c>. O descarte do
/// transporte descarta só o embrulho (tarefa 1.1). Os outros tipos não mudam. As duas dependências
/// do tipo novo são opcionais para os testes que montam a fábrica só com o client nomeado.
/// </para>
/// </summary>
public sealed class McpTransportFactory(
    IHttpClientFactory httpClientFactory,
    IHttpMessageHandlerFactory? handlerFactory = null,
    McpOAuthTokenCache? tokenCache = null)
{
    public const string HttpClientName = "McpToolExecution";

    /// <summary>
    /// Registra o <c>HttpClient</c> nomeado usado pelo transporte. Chamado pelo
    /// <c>Program.cs</c> e pelo guarda do timeout de conexão
    /// (<c>McpToolSetResolverTests</c>): os dois exercitam o MESMO registro (change
    /// timeout-de-conexao-saida-workers, D3).
    /// </summary>
    public static void AddHttpClient(IServiceCollection services)
    {
        // PooledConnectionLifetime explícito (default do SocketsHttpHandler é
        // infinito) — sem isso, conexões deste client de longa duração (reusado
        // entre execuções via IHttpClientFactory) podem ficar presas a um
        // McpServer atrás de proxy/CDN (ex.: Cloudflare) que derruba conexões
        // ociosas do lado dele sem avisar; a próxima tentativa de reuso trava até
        // estourar o timeout de inicialização do MCP em vez de abrir conexão nova.
        //
        // ConnectTimeout: sem ele, um servidor cujo TLS nunca completa só sai do
        // conjunto no InitializationTimeout de 60 s do cliente MCP, com o lock de
        // contexto em posse (medido: 60,1 s; com o timeout, 15,1 s em simulação,
        // porque a sonda server/discover e o initialize esperam cada um a sua
        // conexão). Ver OutboundConnectTimeout.Value para o valor.
        //
        // A política de destino (change mcp-destino-das-requisicoes, D2, D6, D7 e D10): a
        // guarda no ConnectCallback, sem proxy do ambiente e sem seguir redirect, com as
        // opções de Mcp:Destinations (AllowLoopback só no appsettings.Development.json). O
        // Program.cs liga a seção; sem ela valem os padrões da lib. Um DestinationResolver
        // registrado (só em teste) substitui o DNS.
        services.AddOptions<DestinationPolicyOptions>();

        // O pedido de token do tipo OAuth (change mcp-autenticacao-oauth-client-credentials, D8):
        // client próprio, com a mesma guarda, sem proxy e sem redirect (um 307 reenviaria o secret
        // do corpo), o mesmo ConnectTimeout e Timeout infinito: o prazo total de 5 s é do
        // McpOAuthTokenClient. Sem o handler do token: ele é do client do MCP.
        services.AddHttpClient(McpOAuthTokenClient.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var handler = GuardedConnect.CreateHandler(
                    provider.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
                    provider.GetService<DestinationResolver>());
                handler.ConnectTimeout = OutboundConnectTimeout.Value;
                return handler;
            });

        services.AddHttpClient(HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(provider =>
            {
                var handler = GuardedConnect.CreateHandler(
                    provider.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
                    provider.GetService<DestinationResolver>());
                handler.PooledConnectionLifetime = TimeSpan.FromSeconds(30);
                handler.ConnectTimeout = OutboundConnectTimeout.Value;
                return handler;
            });
    }

    // DUPLICAÇÃO REGISTRADA, NÃO EXTRAÍDA (D6 da change
    // mcp-autenticacao-header-customizado; D14 da change
    // mcp-autenticacao-oauth-client-credentials): a montagem do header de BearerToken e de
    // CustomHeader abaixo é a mesma de McpConnectionTester.BuildTransport em apps/api. O
    // gatilho daquela change (a #161 entregar a terceira variante) foi respondido no D14: o tipo
    // OAuth NÃO é a mesma montagem nos dois lados (lá, um token fixo em AdditionalHeaders; aqui,
    // um DelegatingHandler por servidor que renova e repete), então não há o que extrair.
    public HttpClientTransport BuildTransport(string url, McpServerAuthType authType, string? credential, string? authHeaderName, string transportName)
    {
        var transportOptions = new HttpClientTransportOptions
        {
            Endpoint = new Uri(url),
            Name = transportName,
            EnableStandaloneGetStream = false,
        };

        transportOptions.AdditionalHeaders = authType switch
        {
            McpServerAuthType.BearerToken => new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {credential}",
            },
            // Valor cru, sem prefixo, e SEM Authorization — em toda requisição da
            // sessão (POST, GET de stream, DELETE de encerramento, sonda
            // server/discover; design.md, V1).
            McpServerAuthType.CustomHeader => new Dictionary<string, string>
            {
                [authHeaderName!] = credential!,
            },
            _ => null,
        };

        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        return new HttpClientTransport(transportOptions, httpClient, ownsHttpClient: false);
    }

    /// <summary>
    /// O transporte de um servidor OAuthClientCredentials (D5): sem Authorization em
    /// AdditionalHeaders (combinar os dois duplicaria o header, V1), com o embrulho do servidor.
    /// </summary>
    public HttpClientTransport BuildOAuthTransport(McpServer server, string url, McpOAuthConfiguration configuration, string clientSecret, string transportName)
    {
        if (handlerFactory is null || tokenCache is null)
        {
            throw new InvalidOperationException("O transporte OAuth exige o IHttpMessageHandlerFactory e o McpOAuthTokenCache registrados.");
        }

        var transportOptions = new HttpClientTransportOptions
        {
            Endpoint = new Uri(url),
            Name = transportName,
            EnableStandaloneGetStream = false,
        };

        var inner = handlerFactory.CreateHandler(HttpClientName);
        var httpClient = new HttpClient(new McpOAuthBearerHandler(server, configuration, clientSecret, tokenCache) { InnerHandler = inner }, disposeHandler: true);
        return new HttpClientTransport(transportOptions, httpClient, ownsHttpClient: true);
    }

    // Bug em produção: fixar McpClientOptions.ProtocolVersion (ex.:
    // "2025-11-25") faz o SDK pedir exatamente essa versão e recusar
    // downgrade — documentado pelo próprio SDK: "the client requests
    // exactly this version and refuses to downgrade below it, throwing an
    // McpException instead of falling back" (ver mesmo comentário em
    // apps/api/.../McpConnectionTester.cs, não reaproveitado — isolamento
    // entre apps). Um McpServer real vinculado a um agente pode falar
    // qualquer revisão suportada (ex.: "2025-06-18"), então fixar uma
    // versão única quebrava a execução de tool para qualquer servidor que
    // não falasse exatamente a versão fixada. Deixar ProtocolVersion nulo
    // habilita o fallback automático do SDK (sonda `server/discover`, cai
    // para `initialize` negociando a versão real do servidor).
    public static McpClientOptions BuildClientOptions() => new();
}
