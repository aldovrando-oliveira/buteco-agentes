using Buteco.OutboundDestinations;
using Microsoft.Extensions.Options;
using global::A2A.AspNetCore;
using Buteco.Api.A2A;
using Buteco.Api.ExternalApplications;
using Buteco.Api.Agents.Endpoints;
using Buteco.Api.AgentDelegations.Endpoints;
using Buteco.Api.AgentHttpToolBindings.Endpoints;
using Buteco.Api.AgentKnowledgeBindings.Endpoints;
using Buteco.Api.AgentMcpBindings.Endpoints;
using Buteco.Api.Auth;
using Buteco.Api.Identity;
using Buteco.Api.Identity.Federated;
using Buteco.Api.Users.Federated;
using Buteco.Api.Identity.Flow;
using Buteco.Api.Identity.Overview;
using Buteco.Api.Identity.ServiceTokens;
using Buteco.Api.Identity.Validation;
using Buteco.Api.Infrastructure;
using Buteco.Api.Insights;
using Buteco.Api.Insights.Endpoints;
using Buteco.Api.Knowledge.Indexing;
using Buteco.Api.KnowledgeBases.Endpoints;
using Buteco.Api.KnowledgeDocuments.Endpoints;
using Buteco.Api.KnowledgeDocuments.Extraction;
using Buteco.Api.KnowledgeFragments.Endpoints;
using Buteco.Api.KnowledgeSync.Connectors;
using Buteco.Api.KnowledgeSync.Endpoints;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Endpoints;
using Buteco.Api.HttpTools.Testing;
using Buteco.Api.HttpTools.Connectivity;
using Buteco.Api.HttpTools.Endpoints;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.McpServers.Security;
using Buteco.Api.OutboundAuth;
using Buteco.Api.Messaging;
using Buteco.Api.Options;
using Buteco.Api.Providers;
using Buteco.Api.Providers.Vendors;
using Buteco.Api.Providers.Endpoints;
using Buteco.Api.RejectionMetrics;
using Buteco.Api.Users;
using Buteco.Api.Users.AccessLinks;
using Buteco.Api.Users.Account;
using Buteco.Api.Users.Login;
using Buteco.Api.Users.Management;
using Buteco.Api.Users.TwoFactor;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

// O comando de emergência das 2 etapas (design.md da change verificacao-2-etapas-obrigatoria, D6),
// antes de montar o host web: com ele, o processo não sobe Kestrel, rotas nem serviços em segundo
// plano, roda a redefinição e sai. O processo web em execução nunca lê argumentos de requisição.
if (TwoFactorEmergencyCommand.Matches(args))
{
    return await TwoFactorEmergencyCommand.RunAsync(args);
}

// O irmão do lado da senha (design.md da change comando-password-reset-link, D1 a D5): o link de
// redefinição para o último Admin, pelo mesmo ramo e pelas mesmas regras de processo.
if (PasswordResetLinkCommand.Matches(args))
{
    return await PasswordResetLinkCommand.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddInfrastructure(builder.Configuration);
// Scoped, não o default do pacote (Singleton) — os handlers dependem de
// AppDbContext, que é Scoped; Singleton falharia a validação de DI no
// Build() (não é possível consumir um serviço Scoped a partir de um Singleton).
builder.Services.AddMediator(options => options.ServiceLifetime = ServiceLifetime.Scoped);

builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<McpCryptoOptions>(builder.Configuration.GetSection(McpCryptoOptions.SectionName));
builder.Services.Configure<HttpToolCryptoOptions>(builder.Configuration.GetSection(HttpToolCryptoOptions.SectionName));
builder.Services.Configure<PublicUrlOptions>(builder.Configuration.GetSection(PublicUrlOptions.SectionName));

// Configuração da agregação de métricas. O fuso NÃO vem da seção: vem de TZ, a
// mesma variável entregue a apps/workers com :? no compose (design.md, D1). É o
// que faz os dois processos concordarem por construção — sem isso, nada impede o
// balde de sair em UTC enquanto o worker renderiza em America/Sao_Paulo, e 27,7%
// da série muda de barra em silêncio (medido em 23/09/2026, 260 linhas).
builder.Services.Configure<MetricsOptions>(options =>
{
    builder.Configuration.GetSection(MetricsOptions.SectionName).Bind(options);
    options.TimeZone = builder.Configuration["TZ"];
});

// PRIMEIRO TimeProvider de apps/api. Precedente: apps/workers/Program.cs:38.
// Registrado, e não TimeProvider.System resolvido direto no ponto de uso, por
// duas razões: a checagem de fuso valida a instância que a aplicação de fato
// usa, e a janela relativa da agregação fica verificável com FakeTimeProvider —
// resolver o "agora" com now() no SQL a tornaria intestável de forma
// determinística (design.md, D3).
//
// NÃO converte o DateTimeOffset.UtcNow que já existe nas entidades: é trabalho
// de outra change, e misturá-lo aqui tornaria este diff ilegível.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ITaskJobPublisher, RabbitMqTaskJobPublisher>();
builder.Services.AddSingleton<IKnowledgeIndexingJobPublisher, RabbitMqKnowledgeIndexingJobPublisher>();

// Pedido de indexação durável (design.md da change indexacao-sem-job-orfao, D1, D3 e
// D8): o despacho é o ÚNICO dependente do publisher acima no apps/api, chamado no fim
// de cada escrita e pela varredura — o primeiro BackgroundService deste app.
builder.Services.AddSingleton(new KnowledgeIndexingRequestSchedule());
builder.Services.AddSingleton<KnowledgeIndexingDispatchWindow>();
builder.Services.AddSingleton<KnowledgeIndexingRequestDispatcher>();
builder.Services.AddHostedService<KnowledgeIndexingRequestSweepService>();
// Scoped: lê a lista curada do banco (design.md da change modelos-curados-por-provedor, D2).
builder.Services.AddScoped<ProviderCatalogService>();

// A listagem de modelos de cada fornecedor (D4, D5), via DI keyed pelo id do provedor, e
// a checagem de boot nos dois sentidos logo depois (convenção 8).
builder.Services.AddVendorModelListers();
builder.Services.ValidateVendorModelListerRegistrations();

// Escritor da métrica de recusa (design.md da change recusa-motivo-coleta, D8).
// Singleton, como o resto do caminho A2A: ele cria o seu próprio escopo para o
// AppDbContext, porque o EnqueueingAgentHandler que o usa é construído por agente
// pelo AgentA2AServerRegistry, fora do contêiner de requisição.
builder.Services.AddSingleton<RejectionMetricsWriter>();
builder.Services.AddSingleton<IMcpCredentialCipher, AesGcmMcpCredentialCipher>();
builder.Services.AddSingleton<IHttpToolCredentialCipher, AesGcmHttpToolCredentialCipher>();

// Extratores de conteúdo por SourceType, via DI keyed — mesmo idioma dos
// adapters de canal de apps/inbox. A completude do registro é garantida por
// ValidateKnowledgeExtractorRegistrations logo abaixo, nos dois sentidos.
builder.Services.AddKeyedSingleton<IKnowledgeSourceExtractor, MarkdownSourceExtractor>(KnowledgeSourceTypes.Markdown);
builder.Services.AddScoped<KnowledgeContentProcessor>();
builder.Services.ValidateKnowledgeExtractorRegistrations();
// Política de destino das conexões a servidores MCP (design.md da change
// mcp-destino-das-requisicoes, D2, D6, D7 e D10): a guarda no ConnectCallback, sem proxy
// do ambiente e sem seguir redirect. As opções vêm de Mcp:Destinations (AllowLoopback só
// no appsettings.Development.json). Um DestinationResolver registrado (só em teste)
// substitui o DNS.
builder.Services.Configure<DestinationPolicyOptions>(builder.Configuration.GetSection("Mcp:Destinations"));
builder.Services.AddHttpClient(McpConnectionTester.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(services => GuardedConnect.CreateHandler(
        services.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
        services.GetService<DestinationResolver>()));
// O pedido de token do tipo OAuthClientCredentials (change mcp-autenticacao-oauth-client-credentials,
// D8): client próprio, com a mesma guarda de destino e as mesmas opções, sem proxy e sem seguir
// redirect (um 307 reenviaria o secret do corpo). ConnectTimeout de 5 s, e o prazo TOTAL de 5 s é
// do OAuthTokenClient (CancelAfter), por isso o Timeout do HttpClient é infinito. Um client por
// cadastro (change catalogo-de-ferramentas, D7): o nome é a categoria de log, e o pedido de token da
// Ferramenta não entra na do MCP. A configuração dos dois é a mesma.
foreach (var tokenClientName in new[] { McpOAuthTokenCaller.HttpClientName, HttpToolTokenTester.HttpClientName })
{
    builder.Services.AddHttpClient(tokenClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
        .ConfigurePrimaryHttpMessageHandler(services =>
        {
            var handler = GuardedConnect.CreateHandler(
                services.GetRequiredService<IOptions<DestinationPolicyOptions>>().Value,
                services.GetService<DestinationResolver>());
            handler.ConnectTimeout = OAuthTokenClient.Deadline;
            return handler;
        });
}

builder.Services.AddSingleton<OAuthTokenClient>();
builder.Services.AddSingleton<HttpToolTokenTester>();
// O "Testar" da operação (change testar-operacao, D9): o client com a guarda de destino, numa função própria para o
// teste do registro exercitar ESTE registro, e o serviço, que pede o token pelo OAuthTokenClient acima, sem cache.
HttpToolOperationTestHttpClient.Add(builder.Services);
builder.Services.AddSingleton<HttpToolOperationTester>();

// Validação de pasta de base sincronizada no apps/connectors (design.md da change
// criacao-base-sincronizada, D1, D2 e D4). Registrado SEMPRE, e opcional por
// configuração: sem Connectors:BaseUrl o cliente recusa com connectors-not-configured
// antes de criar o HttpClient, e nada mais muda. O endereço é lido das options na
// criação do cliente, e não aqui, para valer o que a configuração final do host diz.
builder.Services.Configure<ConnectorsOptions>(builder.Configuration.GetSection(ConnectorsOptions.SectionName));
// Transient: AddHttpMessageHandler<T> não registra o handler no contêiner. O token que ele
// anexa é gerado no processo pelo emissor (servicos-token-emissor, D2). Registrado aqui, e
// não no AddIdentityIssuer: sem PublicUrl:BaseUrl aquele registro sai cedo, e o handler
// ficaria sem dependência na validação do DI, antes de o boot nomear a chave que falta.
builder.Services.AddSingleton<ServiceAccessTokenIssuer>();
builder.Services.AddTransient<ServiceTokenDelegatingHandler>();
builder.Services.AddHttpClient(ConnectorsFolderClient.HttpClientName, (services, client) =>
    {
        var connectors = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ConnectorsOptions>>().Value;
        if (connectors.IsConfigured)
        {
            client.BaseAddress = new Uri(connectors.BaseUrl!);
        }

        client.Timeout = ConnectorsFolderClient.Timeout;
    })
    .AddHttpMessageHandler<ServiceTokenDelegatingHandler>();
builder.Services.AddSingleton<IConnectorsFolderClient, ConnectorsFolderClient>();
builder.Services.AddSingleton<IMcpConnectionTester, McpConnectionTester>();
builder.Services.AddSingleton<AgentA2AServerRegistry>();
builder.Services.AddSingleton<IAgentA2AServerRegistry>(sp => sp.GetRequiredService<AgentA2AServerRegistry>());
builder.Services.AddSingleton<RoutingA2ARequestHandler>();

// Autenticação das rotas: o access token do próprio emissor, validado pelas chaves do anel
// (design.md da change usuarios-locais-login-emissor, D3.3), num esquema só
// (remover-hmac-token-servico, D1).
builder.Services.AddIssuerTokenAuthentication();
builder.Services.AddSingleton<IAuthorizationHandler, ServiceScopeAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .AddRequirements(new ServiceScopeRequirement())
        .Build());

// Emissor OIDC (design.md da change emissor-oidc-api). O registro não lança, para o
// migration bundle continuar subindo até o Build(): a configuração errada é reprovada por
// ValidateIdentityIssuerConfiguration, abaixo. O esquema do OpenIddict entra AO LADO do
// esquema de política acima, que continua o padrão.
builder.Services.AddIdentityIssuer(builder.Configuration);

// Usuários locais, hash de senha, bloqueio e bootstrap do primeiro Admin (design.md da
// change usuarios-locais-login-emissor, D2 e D4). Sem I/O no registro nem no boot.
builder.Services.AddLocalUsers(builder.Configuration);

// Aplicações externas (design.md da change aplicacoes-externas-credencial, D3): o gerador do
// client_id, trocável no teste do prefixo reservado.
builder.Services.AddSingleton<IExternalApplicationClientIdGenerator, ExternalApplicationClientId>();

var corsOptions = builder.Configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(corsOptions.AllowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Convenção 8, e a razão de ser no boot está no XML doc da extensão: um nome de
// fuso digitado errado não falha aqui por si — ele chega intacto ao AT TIME ZONE
// da agregação e vira 500 no painel, numa requisição de operador.
//
// Diferente de apps/workers, ESTE registro É provado por teste: a suíte de
// apps/api monta o host pela WebApplicationFactory, que roda a composição real
// do Program.cs. Remover esta linha reprova TimeZoneStartupValidationTests
// .RealComposition_WithDivergentTimeZone_FailsToStart.
app.ValidateTimeZoneConfiguration();

// Convenção 8, e pelo mesmo motivo da linha acima: regime de medição sem instante
// configurado NÃO falha por si — ele desliga o recorte daquele grupo e a rota passa
// a responder 0 para período anterior à coleta, que é o oposto do que ela existe
// para preservar (design.md da change recusa-motivo-coleta, D7).
//
// Também provado por teste, pelo mesmo caminho: a WebApplicationFactory roda esta
// composição real. Remover esta linha reprova
// MetricsRegimeStartupValidationTests.RealComposition_WithMissingRegime_FailsToStart.
app.ValidateMetricsRegimeConfiguration();

// Convenção 8: Connectors:BaseUrl presente e inválido derruba o boot; ausente sobe
// com aviso (design.md da change criacao-base-sincronizada, D1). Provado pela
// composição real em ConnectorsConfigurationStartupValidationTests
// .RealComposition_WithInvalidBaseUrl_FailsToStart.
app.ValidateConnectorsConfiguration();

// Convenção 8: url pública ausente ou inválida, ou sem Identity:SigningKeyEncryptionKey,
// derruba o boot (design.md das changes emissor-oidc-api, D8, e usuarios-locais-login-
// emissor, D3.4). Provado pela composição real em IdentityIssuerStartupValidationTests.
app.ValidateIdentityIssuerConfiguration();

// Convenção 8: Identity:FederatedProviders, com a lista fechada de inconsistências
// (design.md da change provedores-federados-google, D3). Sem banco e sem rede.
app.ValidateFederatedProvidersConfiguration();

// Convenção 8: todo subject de destino da tabela de clientes do token do emissor existe na
// tabela de subjects do apps/api (usuarios-locais-login-emissor, D3.3).
app.ValidateIssuerClientSubjects();

// Convenção 8: a chave da credencial das Ferramentas presente, base64 de 32 bytes e distinta das
// outras chaves de cifra (change catalogo-de-ferramentas, D8; R9 da #342). Depois da checagem do
// emissor, que já garantiu as chaves dele. Provado pela composição real em
// HttpToolCredentialKeyStartupValidationTests.
app.ValidateHttpToolCredentialKey();

// Sem UseHttpsRedirection: no compose de servidor (containerizacao-stack-servidor),
// apps/api só recebe tráfego HTTP puro do nginx interno do stack — TLS termina
// fora do stack (nginx/Cloudflare já existentes), sem ForwardedHeaders
// configurado. Redirecionar aqui geraria 307 permanente em todo request via
// proxy. Alinha com apps/inbox, que nunca chamou este middleware.
app.UseCors();

// Antes do UseAuthentication, porque é lá dentro que o OpenIddict monta as opções, em
// toda requisição, e sem chave a montagem lança: até o anel carregar, toda rota
// responde 503 com Retry-After (design.md da change emissor-oidc-api, D6).
app.UseIdentityKeyRingGate();
app.UseAuthentication();
app.UseAuthorization();

// O limite global do POST /auth/session; as outras rotas passam sem limitador
// (design.md da change usuarios-locais-login-emissor, D4).
app.UseRateLimiter();

app.MapHealthChecks("/health")
    .AllowAnonymous()
    .WithMetadata(new AnonymousRouteClassification(AnonymousRouteReason.HealthProbe));
app.MapSessionEndpoints();
app.MapAuthorizeEndpoint();
app.MapAccountTwoFactorEndpoints();
app.MapUserTwoFactorResetEndpoint();
app.MapAccountEndpoints();
app.MapAccountSessionEndpoints();
app.MapUserEndpoints();
app.MapInvitationEndpoints();
app.MapExternalApplicationEndpoints();
app.MapExternalApplicationAgentEndpoints();
app.MapPasswordResetEndpoints();
app.MapAccessLinkPublicEndpoints();
app.MapFederatedLoginEndpoints();
app.MapFederatedAccountEndpoints();
app.MapIdentityOverviewEndpoint();
app.MapEndSessionEndpoint();
app.MapAgentEndpoints();
app.MapProviderEndpoints();
app.MapProviderCurationEndpoints();
app.MapMcpServerEndpoints();
app.MapHttpToolEndpoints();
app.MapHttpToolOperationEndpoints();
app.MapHttpToolOperationTestEndpoints();
app.MapAgentMcpBindingEndpoints();
app.MapAgentDelegationEndpoints();
app.MapAgentKnowledgeBindingEndpoints();
app.MapAgentHttpToolBindingEndpoints();
app.MapKnowledgeBaseEndpoints();
app.MapKnowledgeDocumentEndpoints();
app.MapKnowledgeSyncEndpoints();
app.MapKnowledgeIndexEndpoints();
app.MapInsightsEndpoints();
// O filtro da aplicação externa vai no grupo que o MapA2A devolve: roda antes do processador JSON-RPC do
// SDK, só para o subject application (agentes-por-aplicacao, D2).
app.MapA2A(app.Services.GetRequiredService<RoutingA2ARequestHandler>(), "/agents/{id}/a2a")
    .AddEndpointFilter(new ApplicationA2AFilter(app.Services.GetRequiredService<IServiceScopeFactory>()));
app.MapAgentCardEndpoint();

// Falha o startup se alguma rota não estiver classificada como
// autenticada (padrão) ou anônima com motivo documentado (design.md,
// Decision 4) — mesmo padrão de ValidateChannelAdapterRegistrations
// (apps/inbox). Precisa rodar depois de todos os Map* acima.
app.ValidateRouteAuthenticationClassification(
    "/health",
    "/auth/session",
    "/auth/invitation",
    "/auth/invitation/accept",
    "/auth/password-reset",
    "/auth/password-reset/complete",
    FederatedLogin.StartPath,
    FederatedLogin.CallbackPath,
    FederatedLogin.ProvidersPath,
    FederatedLogin.RefusalPath,
    FederatedLogin.InvitationStartPath,
    "/connect/authorize",
    "/connect/logout",
    "/agents/{id:guid}/.well-known/agent-card.json");

// Cada rota das listas dos subjects de serviço precisa existir entre os
// endpoints mapeados (design.md da change catalogo-base-sincronizada, D6;
// convenção 8). Também depois de todos os Map*.
app.ValidateServiceScopeRoutes(ServiceScopeAuthorizationHandler.ServiceRoutes);

// Toda rota autenticada está na tabela de papéis do painel ou na lista de um subject de
// serviço, e toda entrada das duas tem rota (design.md da change papeis-no-token, D2;
// convenção 8). Também depois de todos os Map*. Provado pela composição real em
// RouteDeclarationValidationTests.RealComposition_EveryAuthenticatedRouteIsDeclared.
app.ValidateRouteDeclarations(RoleRoutes.Table, ServiceScopeAuthorizationHandler.ServiceRoutes);

// Os endpoints do emissor não são RouteEndpoint, e a checagem de rotas anônimas acima
// não os vê. Esta compara as URIs configuradas no servidor OIDC com a lista esperada,
// nos dois sentidos, e com as rotas mapeadas (design.md da change emissor-oidc-api,
// D8). Remover esta linha reprova
// IdentityIssuerStartupValidationTests.RealComposition_WithIntrospectionEndpoint_FailsToStart.
app.ValidateIdentityIssuerEndpoints();

app.Run();
return 0;

public partial class Program;
