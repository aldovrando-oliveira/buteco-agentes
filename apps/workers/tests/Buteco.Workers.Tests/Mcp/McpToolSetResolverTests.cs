using System.Diagnostics;
using System.Net;
using Buteco.OutboundDestinations;
using System.Text.Json;
using Buteco.Workers.Infrastructure;
using Buteco.Workers.Mcp;
using Buteco.Workers.Mcp.Security;
using Buteco.Workers.Tests.Mcp.Support;
using Buteco.Workers.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Buteco.Workers.Tests.Mcp;

/// <summary>
/// Cobre a change apps-workers-execucao-mcp: descoberta, filtragem por
/// AllowedTools, degradação por servidor, prefixo de nome e ciclo de vida da
/// conexão de <see cref="McpToolSetResolver"/> (ver design.md, Decisions
/// 2/3/4/5). Testa o resolver diretamente (sem AgentExecutionService/
/// ChatClientAgent) — as tabelas mcp_servers/agent_mcp_servers são seedadas
/// via SQL cru (mesmo padrão de SeedAgentAsync em HistorySummarizationTests),
/// porque as entidades mirror são read-only (sem setters públicos).
/// </summary>
public class McpToolSetResolverTests(WorkerInfrastructureFixture fixture) : IClassFixture<WorkerInfrastructureFixture>
{
    private const string EncryptionKey = "NtxqjqnKG3sqy52PFRh/SGk573bsE9TrDtKOsDiR8uc=";
    private const string OtherEncryptionKey = "YWxsLXplcm9lcy1rZXktZm9yLXRlc3Rpbmctb25seS0=";

    [Fact]
    public async Task ResolveAsync_ToolAllowedAndOfferedByServer_IsIncluded()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search"), new FakeMcpTool("write")],
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor A", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        Assert.Equal("Servidor_A__search", tool.Name);
    }

    [Fact]
    public async Task ResolveAsync_McpServerSpeaksOlderProtocolVersion_ToolIsStillResolved()
    {
        // Regressão: bug reportado em produção — um McpServer real que fala
        // uma revisão anterior do protocolo (aqui, "2025-06-18", ainda
        // amplamente usada) fazia a resolução de tools falhar com
        // "Server protocol version mismatch" quando McpClientOptions
        // .ProtocolVersion vinha fixado em "2025-11-25" (ver
        // McpTransportFactory.BuildClientOptions) — degradaria o servidor
        // inteiro para fora do conjunto de tools de toda execução do agente.
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            InitializeProtocolVersion = "2025-06-18",
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor A", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        Assert.Equal("Servidor_A__search", tool.Name);
    }

    [Fact]
    public async Task ResolveAsync_ToolNotInAllowedTools_IsExcluded()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search"), new FakeMcpTool("write")],
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor A", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.DoesNotContain(toolSet.Tools, tool => tool.Name.EndsWith("__write", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ResolveAsync_AllowedToolNoLongerOfferedByServer_IsExcludedWithoutError()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        // Servidor só oferece "search" — "delete" foi removida desde que o
        // vínculo foi configurado (drift, ver design.md, Decision 2).
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor A", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search", "delete"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        Assert.Equal("Servidor_A__search", tool.Name);
    }

    [Fact]
    public async Task ResolveAsync_EmptyAllowedTools_ResultsInZeroToolsFromThatServer()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search"), new FakeMcpTool("write")],
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor A", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, []);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        // Ainda assim conecta e chama tools/list — sem tratamento especial
        // de "if allowedTools vazio", cai da interseção (Decision 2).
        Assert.Equal(1, handler.CountRequests(serverUrl, "tools/list"));
    }

    [Fact]
    public async Task ResolveAsync_AgentWithNoMcpServerLinked_ResultsInZeroToolsWithoutAnyConnectionAttempt()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var handler = new FakeMcpServerHttpMessageHandler();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Equal(0, handler.TotalRequestsReceived);
    }

    [Fact]
    public async Task ResolveAsync_InactiveMcpServer_IsExcludedWithoutConnectionAttempt()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor Inativo", serverUrl, isActive: false);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Equal(0, handler.TotalRequestsReceived);
    }

    [Fact]
    public async Task ResolveAsync_UnreachableMcpServer_IsExcludedFromToolSet()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var reachableUrl = UniqueServerUrl();
        var unreachableUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(reachableUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(unreachableUrl, new FakeMcpServerConfig { Unreachable = true });

        var reachableServerId = await SeedMcpServerAsync("Servidor Alcançável", reachableUrl);
        var unreachableServerId = await SeedMcpServerAsync("Servidor Inalcançável", unreachableUrl);
        await SeedAgentMcpServerAsync(agentId, reachableServerId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, unreachableServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        Assert.Equal("Servidor_Alcan__vel__search", tool.Name);
    }

    [Fact]
    public async Task ResolveAsync_AllLinkedMcpServersUnreachable_ResultsInZeroToolsWithoutThrowing()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var urlA = UniqueServerUrl();
        var urlB = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(urlA, new FakeMcpServerConfig { Unreachable = true });
        handler.ConfigureServer(urlB, new FakeMcpServerConfig { Unreachable = true });

        var serverIdA = await SeedMcpServerAsync("Servidor A", urlA);
        var serverIdB = await SeedMcpServerAsync("Servidor B", urlB);
        await SeedAgentMcpServerAsync(agentId, serverIdA, ["search"]);
        await SeedAgentMcpServerAsync(agentId, serverIdB, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
    }

    /// <summary>
    /// GUARDA DO TIMEOUT DE CONEXÃO (change timeout-de-conexao-saida-workers, #46).
    /// Usa o REGISTRO DE PRODUÇÃO (<see cref="McpTransportFactory.AddHttpClient"/>,
    /// o mesmo que o <c>Program.cs</c> chama), não o handler falso dos outros
    /// testes desta classe, e aponta o servidor para um listener que aceita o TCP e
    /// nunca completa o TLS.
    ///
    /// <para>
    /// Reprova de duas formas distintas: <b>sem timeout de conexão</b>, pelo tempo
    /// (o servidor só sai do conjunto no <c>InitializationTimeout</c> de 60 s);
    /// <b>com o timeout e sem o filtro do D4</b>, por exceção, porque o
    /// <c>ConnectTimeout</c> chega como <c>TaskCanceledException</c> e o
    /// <c>catch</c> que só excluía <c>OperationCanceledException</c> o deixava
    /// escapar. A task cairia em vez de degradar.
    /// </para>
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ServerWhoseConnectionNeverCompletes_IsExcludedWithinTheConnectTimeout()
    {
        using var listener = new SilentTlsListener();
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverId = await SeedMcpServerAsync("Servidor Mudo", $"{listener.Url}/mcp");
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);

        var services = new ServiceCollection();
        McpTransportFactory.AddHttpClient(services);
        // O listener mudo está em 127.0.0.1, e o loopback passou a ser recusado por padrão
        // (change mcp-destino-das-requisicoes, D10): sem isto, a guarda recusaria antes do
        // TCP, e este guarda deixaria de medir o timeout de conexão.
        services.Configure<DestinationPolicyOptions>(options => options.AllowLoopback = true);
        await using var provider = services.BuildServiceProvider();
        var cipher = new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey }));
        var resolver = new McpToolSetResolver(
            cipher,
            new McpTransportFactory(provider.GetRequiredService<IHttpClientFactory>()),
            NullLogger<McpToolSetResolver>.Instance);

        // O limite é o do lock (30 s), não o medido: sonda server/discover (5 s) +
        // initialize, com a tentativa de conexão da sonda ainda pendente, deu
        // 15,7 s com a correção. Sem ela, 60 s (InitializationTimeout).
        var limit = TimeSpan.FromSeconds(30);
        using var budget = new CancellationTokenSource(limit + TimeSpan.FromSeconds(5));
        var stopwatch = Stopwatch.StartNew();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await resolver.ResolveAsync(dbContext, agentId, budget.Token);
        stopwatch.Stop();

        Assert.Empty(toolSet.Tools);
        Assert.True(
            stopwatch.Elapsed < limit,
            $"O servidor saiu do conjunto em {stopwatch.Elapsed.TotalSeconds:0.0} s; o limite é {limit.TotalSeconds:0} s.");
        Assert.True(listener.AcceptedConnections > 0, "O resolvedor nem chegou a abrir conexão com o listener.");
    }

    [Fact]
    public async Task ResolveAsync_CredentialThatCannotBeDecrypted_DegradesOnlyThatServer()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var reachableUrl = UniqueServerUrl();
        var badCredentialUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(reachableUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(badCredentialUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var reachableServerId = await SeedMcpServerAsync("Servidor OK", reachableUrl);

        // Credencial cifrada com uma chave diferente da configurada no
        // resolver — decrypt falha com CryptographicException.
        var cipherWithOtherKey = new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = OtherEncryptionKey }));
        var badEncryptedCredential = cipherWithOtherKey.Encrypt("token-qualquer");
        var badCredentialServerId = await SeedMcpServerAsync("Servidor Credencial Ruim", badCredentialUrl, authType: "BearerToken", encryptedCredential: badEncryptedCredential);

        await SeedAgentMcpServerAsync(agentId, reachableServerId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, badCredentialServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        Assert.Equal("Servidor_OK__search", tool.Name);
        Assert.Equal(0, handler.CountRequests(badCredentialUrl, "initialize"));
    }

    [Fact]
    public async Task ResolveAsync_SameToolNameOnTwoLinkedServers_BothAppearDistinguishableByPrefix()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var urlA = UniqueServerUrl();
        var urlB = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(urlA, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            ToolCallResult = _ => "resultado do servidor A",
        });
        handler.ConfigureServer(urlB, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            ToolCallResult = _ => "resultado do servidor B",
        });

        var serverIdA = await SeedMcpServerAsync("Servidor A", urlA);
        var serverIdB = await SeedMcpServerAsync("Servidor B", urlB);
        await SeedAgentMcpServerAsync(agentId, serverIdA, ["search"]);
        await SeedAgentMcpServerAsync(agentId, serverIdB, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal(2, toolSet.Tools.Count);
        Assert.Contains(toolSet.Tools, tool => tool.Name == "Servidor_A__search");
        Assert.Contains(toolSet.Tools, tool => tool.Name == "Servidor_B__search");

        var toolA = Assert.IsAssignableFrom<AIFunction>(toolSet.Tools.Single(tool => tool.Name == "Servidor_A__search"));
        var toolB = Assert.IsAssignableFrom<AIFunction>(toolSet.Tools.Single(tool => tool.Name == "Servidor_B__search"));

        var resultA = await toolA.InvokeAsync(new AIFunctionArguments(), CancellationToken.None);
        var resultB = await toolB.InvokeAsync(new AIFunctionArguments(), CancellationToken.None);

        // Cada tool roteia para o servidor MCP correto quando chamada, apesar
        // do nome original idêntico ("search") nos dois.
        Assert.Contains("resultado do servidor A", resultA?.ToString());
        Assert.Contains("resultado do servidor B", resultB?.ToString());
    }

    [Fact]
    public async Task ResolveAsync_McpServerNameWithSpace_IsSanitizedToValidProviderFunctionName()
    {
        // Regressão: bug reportado em produção — um McpServer chamado
        // "Zendesk MCP" (espaço, nome cadastrado livremente via apps/api)
        // fazia toda chamada ao Gemini falhar com
        // "Invalid function name" (function_declarations[i].name), porque o
        // espaço não sanitizado ia parar direto no nome exposto ao LLM.
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("read")] });

        var mcpServerId = await SeedMcpServerAsync("Zendesk MCP", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["read"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        Assert.Equal("Zendesk_MCP__read", tool.Name);
    }

    [Theory]
    [InlineData("Slack: Support & Ops")]
    [InlineData("123 API")]
    [InlineData("Servidor Alcançável")]
    public async Task ResolveAsync_McpServerNameWithCharactersOutsideSafeCharset_ProducesNameValidForAllSupportedProviders(
        string serverName)
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("run")] });

        var mcpServerId = await SeedMcpServerAsync(serverName, serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["run"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var tool = Assert.Single(toolSet.Tools);
        // Interseção das regras de nome de function/tool dos três provedores
        // suportados (ChatClientResolver: OpenAI, Anthropic, Gemini) — a
        // OpenAI é a mais restritiva: só [a-zA-Z0-9_-], começando por
        // letra/underscore, máximo 64 caracteres.
        Assert.Matches("^[A-Za-z_][A-Za-z0-9_-]{0,63}$", tool.Name);
    }

    [Fact]
    public async Task DisposeAsync_ClosesConnections_SubsequentToolCallFails()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("ping")] });

        var mcpServerId = await SeedMcpServerAsync("Servidor A", serverUrl);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["ping"]);

        await using var dbContext = CreateDbContext();
        var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);
        var tool = Assert.IsAssignableFrom<AIFunction>(Assert.Single(toolSet.Tools));

        // Chamável antes do dispose.
        await tool.InvokeAsync(new AIFunctionArguments(), CancellationToken.None);

        await toolSet.DisposeAsync();

        await Assert.ThrowsAnyAsync<Exception>(
            () => tool.InvokeAsync(new AIFunctionArguments(), CancellationToken.None).AsTask());
    }

    [Fact]
    public async Task ResolveAsync_TwoServersWhoseNamesSanitizeToTheSameString_ComposesTheSameName()
    {
        // Guarda da change dedupe-global-nome-de-tool (design.md, V5): o
        // requisito "Distinção de tools com nomes iguais entre servidores
        // diferentes" já promete que uma não oculte a outra, mas o cenário que o
        // guardava usava servidores de nomes DIFERENTES. Sanitize mapeia todo
        // caractere fora de [a-zA-Z0-9_-] para "_", então dois nomes que só
        // diferem em pontuação colidem — e McpToolSetResolver não tem dedupe
        // nenhum. Este é o caminho de colisão mais alcançável hoje.
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);

        var urlA = UniqueServerUrl();
        var urlB = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(urlA, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(urlB, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var serverAId = await SeedMcpServerAsync("Zendesk MCP", urlA);
        var serverBId = await SeedMcpServerAsync("Zendesk.MCP", urlB);
        await SeedAgentMcpServerAsync(agentId, serverAId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, serverBId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        // As duas tools estão no conjunto, com o MESMO nome — e isso é o
        // contrato deste resolvedor, não um defeito dele: ele compõe e
        // sanitiza, e a unicidade é garantida no ponto que une este conjunto ao
        // de delegação (ToolNameDeduplicator, Decisão 1). A distinção que o
        // requisito de mcp-tool-execution promete é verificada no seam de
        // produção, em AgentToolNamespaceTests.
        Assert.Equal(2, toolSet.Tools.Count);
        Assert.All(toolSet.Tools, tool => Assert.Equal("Zendesk_MCP__search", tool.Name));
    }

    [Fact]
    public async Task ResolveAsync_TwoServersSharingTheFirst64CharactersOfTheirNames_ComposesTheSameTruncatedName()
    {
        // Segunda brecha de V5: Sanitize trunca em 64, então dois McpServer.Name
        // que compartilham o prefixo de 64 caracteres produzem exatamente o
        // mesmo nome de tool — e o "__" separador nem sobrevive à truncagem.
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);

        var sharedPrefix = new string('s', ToolNameSanitizer.MaxToolNameLength);
        var urlA = UniqueServerUrl();
        var urlB = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(urlA, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(urlB, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var serverAId = await SeedMcpServerAsync($"{sharedPrefix}-alfa", urlA);
        var serverBId = await SeedMcpServerAsync($"{sharedPrefix}-beta", urlB);
        await SeedAgentMcpServerAsync(agentId, serverAId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, serverBId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        // Mesma fronteira de contrato do teste acima: a truncagem apaga a
        // diferença entre os dois nomes de servidor, e o resolvedor entrega os
        // dois nomes iguais. Quem resolve é o deduplicador global.
        Assert.Equal(2, toolSet.Tools.Count);
        var names = toolSet.Tools.Select(tool => tool.Name).ToList();
        Assert.All(names, name => Assert.Equal(ToolNameSanitizer.MaxToolNameLength, name.Length));
        Assert.Single(names.Distinct(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ResolveAsync_SameBindingSet_ProducesToolsInTheSameOrder_AcrossExecutions()
    {
        // Cenário da spec (mcp-tool-execution, "Ordem determinística da
        // resolução de tools MCP"). Pode passar sem o orderby: ausência de
        // ordenação não garante ordem ERRADA, só não garante ordem NENHUMA — o
        // que este teste prende é a ordem que a Decisão 8 estabelece.
        var agentId = Guid.NewGuid();
        var handler = new FakeMcpServerHttpMessageHandler();
        await SeedFourServersAsync(agentId, handler);

        await using var dbContext = CreateDbContext();
        var resolver = CreateResolver(handler);

        await using var first = await resolver.ResolveAsync(dbContext, agentId, CancellationToken.None);
        var firstNames = first.Tools.Select(tool => tool.Name).ToList();
        await using var second = await resolver.ResolveAsync(dbContext, agentId, CancellationToken.None);
        var secondNames = second.Tools.Select(tool => tool.Name).ToList();

        Assert.Equal(firstNames, secondNames);
    }

    [Fact]
    public async Task ResolveAsync_SameBindingSet_OrdersToolsByMcpServerId()
    {
        // Decisão 8: a ordenação é por McpServerId, não por nome (o nome é
        // editável, o identificador não). A ordem esperada é lida do próprio
        // banco com ORDER BY "McpServerId" — e não de Guid.CompareTo do .NET,
        // que ordena uuid de forma diferente do Postgres (o .NET compara os
        // três primeiros grupos como inteiros little-endian, o Postgres compara
        // byte a byte). Comparar contra a ordenação do .NET faria este teste
        // reprovar mesmo com o orderby correto no lugar.
        var agentId = Guid.NewGuid();
        var handler = new FakeMcpServerHttpMessageHandler();
        await SeedFourServersAsync(agentId, handler);

        await using var dbContext = CreateDbContext();
        var expectedNames = await dbContext.Database
            .SqlQuery<string>($"""
                 SELECT s."Name" AS "Value"
                 FROM agent_mcp_servers b
                 JOIN mcp_servers s ON s."Id" = b."McpServerId"
                 WHERE b."AgentId" = {agentId}
                 ORDER BY b."McpServerId"
                 """)
            .ToListAsync();

        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal(
            expectedNames.Select(name => ToolNameSanitizer.Sanitize($"{name}__search")).ToList(),
            toolSet.Tools.Select(tool => tool.Name).ToList());
    }

    // --- Tipo CustomHeader (change mcp-autenticacao-header-customizado) -----

    [Fact]
    public async Task ResolveAsync_CustomHeader_IncludesTheTools_AndNoRequestCarriesAuthorization()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            RequiredHeader = ("X-API-TOKEN", "SEGREDO-workers"),
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor Header", serverUrl, authType: "CustomHeader", encryptedCredential: Encrypt("SEGREDO-workers"), authHeaderName: "X-API-TOKEN");
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using (var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None))
        {
            var tool = Assert.Single(toolSet.Tools);
            Assert.Equal("Servidor_Header__search", tool.Name);
        }

        var received = handler.HeadersReceivedBy(serverUrl);
        Assert.NotEmpty(received);
        Assert.All(received, headers => Assert.Equal("SEGREDO-workers", headers["X-API-TOKEN"]));
        Assert.All(received, headers => Assert.False(headers.ContainsKey("Authorization")));
    }

    [Fact]
    public async Task ResolveAsync_BearerToken_StillIncludesTheTools()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig
        {
            AvailableTools = [new FakeMcpTool("search")],
            RequiredBearerToken = "SEGREDO-bearer",
        });

        var mcpServerId = await SeedMcpServerAsync("Servidor Bearer", serverUrl, authType: "BearerToken", encryptedCredential: Encrypt("SEGREDO-bearer"));
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal("Servidor_Bearer__search", Assert.Single(toolSet.Tools).Name);
    }

    [Fact]
    public async Task ResolveAsync_CustomHeaderWithoutHeaderName_IsExcludedWithoutAnyRequest()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var mcpServerId = await SeedMcpServerAsync("Servidor Sem Nome", serverUrl, authType: "CustomHeader", encryptedCredential: Encrypt("SEGREDO-sem-nome"), authHeaderName: null);
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Empty(handler.HeadersReceivedBy(serverUrl));
    }

    // Guarda da tarefa 7.7 (D5): com HasConversion<string>() a leitura desta
    // linha lança fora do try por servidor e derruba a resolução inteira (V6).
    [Fact]
    public async Task ResolveAsync_UnknownAuthType_ExcludesOnlyThatServer_WithoutThrowingOrConnecting()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var validUrl = UniqueServerUrl();
        var unknownUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(validUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(unknownUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var validId = await SeedMcpServerAsync("Servidor Valido", validUrl);
        var unknownId = await SeedMcpServerAsync("Servidor Futuro", unknownUrl, authType: "FuturoTipo", encryptedCredential: Encrypt("SEGREDO-futuro"));
        await SeedAgentMcpServerAsync(agentId, validId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, unknownId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal("Servidor_Valido__search", Assert.Single(toolSet.Tools).Name);
        Assert.Empty(handler.HeadersReceivedBy(unknownUrl));
    }

    // Guarda da tarefa 7.8 (D3): sem a reconferência, o SDK lança
    // InvalidOperationException com o VALOR do header — a credencial decifrada —
    // na mensagem, e o LogWarning(exception, ...) do resolver a grava (V2, V3).
    // Lê as linhas REAIS do logger: mensagem formatada e exceção completa.
    [Fact]
    public async Task ResolveAsync_HeaderNameRejectedByDotNet_ExcludesTheServer_AndNoLogLineCarriesTheSecret()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var mcpServerId = await SeedMcpServerAsync("Servidor Content-Type", serverUrl, authType: "CustomHeader", encryptedCredential: Encrypt("SEGREDO-no-log"), authHeaderName: "Content-Type");
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.NotEmpty(logger.Lines);
        Assert.All(logger.Lines, line => Assert.DoesNotContain("SEGREDO-no-log", line));
        Assert.Empty(handler.HeadersReceivedBy(serverUrl));
    }

    // ---- Credencial salva que não pode ir num header (#167; change mcp-credencial-valor-validado, D2 e D4) ----

    [Fact]
    public async Task ResolveAsync_SavedBearerWithLineBreak_ExcludesOnlyThatServer_WithoutRequest_AndLogsTheEventWithoutTheValue()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var badUrl = UniqueServerUrl();
        var goodUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(badUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        handler.ConfigureServer(goodUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var badId = await SeedMcpServerAsync("Servidor Ruim", badUrl, authType: "BearerToken", encryptedCredential: Encrypt("sentinela-167\r\nX-Injetado: 1"));
        var goodId = await SeedMcpServerAsync("Servidor Bom", goodUrl);
        await SeedAgentMcpServerAsync(agentId, badId, ["search"]);
        await SeedAgentMcpServerAsync(agentId, goodId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal("Servidor_Bom__search", Assert.Single(toolSet.Tools).Name);
        Assert.Empty(handler.HeadersReceivedBy(badUrl));
        var savedCredentialEvents = logger.Events.Where(entry => entry.EventId.Name == "McpServerSavedCredentialRejected").ToList();
        Assert.False(Assert.Single(savedCredentialEvents).HasException);
        Assert.Contains(logger.Lines, line => line.Contains(badId.ToString(), StringComparison.OrdinalIgnoreCase) && line.Contains("SavedCredentialInvalid"));
        Assert.All(logger.Lines, line => Assert.DoesNotContain("sentinela-167", line));
    }

    [Fact]
    public async Task ResolveAsync_SavedCustomHeaderWithNullCharacter_IsExcludedWithoutRequest()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var mcpServerId = await SeedMcpServerAsync("Servidor Nulo", serverUrl, authType: "CustomHeader", encryptedCredential: Encrypt("SEGREDO-nulo\0"), authHeaderName: "X-API-TOKEN");
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Empty(handler.HeadersReceivedBy(serverUrl));
        Assert.Contains(logger.Events, entry => entry.EventId.Name == "McpServerSavedCredentialRejected");
        Assert.All(logger.Lines, line => Assert.DoesNotContain("SEGREDO-nulo", line));
    }

    // O par negativo (D2): espaço nas pontas não é reconferido na linha salva, e o servidor
    // continua no conjunto.
    [Fact]
    public async Task ResolveAsync_SavedBearerWithEdgeSpace_StaysInTheSet()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });

        var mcpServerId = await SeedMcpServerAsync("Servidor Ponta", serverUrl, authType: "BearerToken", encryptedCredential: Encrypt("abc "));
        await SeedAgentMcpServerAsync(agentId, mcpServerId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal("Servidor_Ponta__search", Assert.Single(toolSet.Tools).Name);
        Assert.DoesNotContain(logger.Events, entry => entry.EventId.Name == "McpServerSavedCredentialRejected");
    }

    // ---- Política de destino (change mcp-destino-das-requisicoes, D2, D7, D10 e D11) ----
    // Pelo registro de produção (McpTransportFactory.AddHttpClient), com o DNS trocado por
    // um DestinationResolver de teste.

    [Fact]
    public async Task ResolveAsync_ServerResolvingToMetadata_IsExcluded_WithoutConnection_AndTheLogSaysDestinationBlocked()
    {
        var logger = new CapturingLogger<McpToolSetResolver>();
        var (agentId, provider) = await SeedWithRealRegistrationAsync(
            "http://metadados.teste/mcp", new() { ["metadados.teste"] = ["169.254.169.254"] }, configure: null);
        await using (provider)
        {
            await using var dbContext = CreateDbContext();
            await using var toolSet = await RealResolver(provider, logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

            Assert.Empty(toolSet.Tools);
            var line = Assert.Single(logger.Lines);
            Assert.Contains("DestinationBlocked", line);
            Assert.Contains("AlwaysBlocked", line);
            Assert.DoesNotContain("169.254", line);
        }
    }

    [Fact]
    public async Task ResolveAsync_ServerAnsweringRedirect_IsExcluded_AndTheTargetReceivesNothing()
    {
        using var target = new RedirectingListener(status: 200);
        using var server = new RedirectingListener(status: 307, location: $"{target.Url}/mcp");
        var logger = new CapturingLogger<McpToolSetResolver>();
        var (agentId, provider) = await SeedWithRealRegistrationAsync(
            $"{server.Url}/mcp", [], options => options.AllowLoopback = true);
        await using (provider)
        {
            await using var dbContext = CreateDbContext();
            await using var toolSet = await RealResolver(provider, logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

            Assert.Empty(toolSet.Tools);
            Assert.True(server.AcceptedConnections > 0);
            Assert.Equal(0, target.AcceptedConnections);
            var line = Assert.Single(logger.Lines);
            Assert.Contains("RedirectRefused", line);
            Assert.Contains("307", line);
        }
    }

    [Fact]
    public async Task ResolveAsync_LoopbackServer_WithDefaultOptions_IsExcluded_WithoutConnection()
    {
        using var server = new RedirectingListener(status: 200);
        var logger = new CapturingLogger<McpToolSetResolver>();
        var (agentId, provider) = await SeedWithRealRegistrationAsync($"{server.Url}/mcp", [], configure: null);
        await using (provider)
        {
            await using var dbContext = CreateDbContext();
            await using var toolSet = await RealResolver(provider, logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

            Assert.Empty(toolSet.Tools);
            Assert.Equal(0, server.AcceptedConnections);
            Assert.Contains("Loopback", Assert.Single(logger.Lines));
        }
    }

    [Fact]
    public async Task ResolveAsync_PrivateNetworkServer_WithTheOptionOff_IsExcluded()
    {
        var logger = new CapturingLogger<McpToolSetResolver>();
        var (agentId, provider) = await SeedWithRealRegistrationAsync(
            "http://interno.teste/mcp", new() { ["interno.teste"] = ["192.168.1.10"] }, options => options.AllowPrivateNetwork = false);
        await using (provider)
        {
            await using var dbContext = CreateDbContext();
            await using var toolSet = await RealResolver(provider, logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

            Assert.Empty(toolSet.Tools);
            Assert.Contains("PrivateNetwork", Assert.Single(logger.Lines));
        }
    }

    // Falha de DNS pelo caminho de produção (convenção 11): o registro real com o resolvedor
    // PADRÃO da lib, sem o de teste. A categoria de rede do log continua
    // NameResolutionError com a resolução feita dentro da guarda. O nome .invalid nunca
    // resolve (RFC 6761).
    [Fact]
    public async Task ResolveAsync_NameThatDoesNotExist_ThroughTheRealGuard_LogsNameResolutionError()
    {
        var logger = new CapturingLogger<McpToolSetResolver>();
        var (agentId, provider) = await SeedWithRealRegistrationAsync("http://nome-que-nao-existe-320.invalid/mcp", [], configure: null, fakeDns: false);
        await using (provider)
        {
            await using var dbContext = CreateDbContext();
            await using var toolSet = await RealResolver(provider, logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

            Assert.Empty(toolSet.Tools);
            var line = Assert.Single(logger.Lines);
            Assert.Contains("HostUnreachable", line);
            Assert.Contains("NameResolutionError", line);
        }
    }

    // Acordo com o registro real (convenção 11): a guarda, sem proxy, sem redirect, com o
    // tempo de vida e o timeout de conexão que o apps/workers já tinha.
    [Fact]
    public void RegisteredPrimaryHandler_HasTheGuard_NoProxy_NoRedirect_AndKeepsTheTimeouts()
    {
        var services = new ServiceCollection();
        McpTransportFactory.AddHttpClient(services);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<HttpClientFactoryOptions>>().Get(McpTransportFactory.HttpClientName);
        var builder = new TestHandlerBuilder(provider);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        var handler = Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler);
        Assert.NotNull(handler.ConnectCallback);
        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
        Assert.Equal(TimeSpan.FromSeconds(30), handler.PooledConnectionLifetime);
        Assert.Equal(Buteco.Workers.Http.OutboundConnectTimeout.Value, handler.ConnectTimeout);
    }

    // Acordo da versão HTTP (V16, G15): o transporte do SDK entrega ao handler primário real
    // requisições em 1.1, sem subida de versão.
    [Fact]
    public async Task SdkRequests_ReachThePrimaryHandler_AsHttp11_WithoutUpgrade()
    {
        using var server = new RedirectingListener(status: 307, location: "http://127.0.0.1:1/mcp");
        var spy = new VersionSpy();
        var (agentId, provider) = await SeedWithRealRegistrationAsync(
            $"{server.Url}/mcp", [], options => options.AllowLoopback = true, spy);
        await using (provider)
        {
            await using var dbContext = CreateDbContext();
            await using var toolSet = await RealResolver(provider, NullLogger<McpToolSetResolver>.Instance).ResolveAsync(dbContext, agentId, CancellationToken.None);

            Assert.NotEmpty(spy.Requests);
            Assert.All(spy.Requests, request =>
            {
                Assert.Equal(System.Net.HttpVersion.Version11, request.Version);
                Assert.Equal(HttpVersionPolicy.RequestVersionOrLower, request.Policy);
            });
        }
    }

    // Log sem conteúdo da resposta (D11; #318), com o handler falso.
    [Fact]
    public async Task ResolveAsync_ConnectionFailsWithErrorBody_LogsReasonAndStatus_WithoutTheBody()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { RespondWithStatus = HttpStatusCode.InternalServerError, ErrorBody = "SENTINELA-LOG-320" });
        var serverId = await SeedMcpServerAsync("Servidor 500", serverUrl);
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        var line = Assert.Single(logger.Lines);
        Assert.Contains("UnexpectedResponse", line);
        Assert.Contains("500", line);
        Assert.DoesNotContain("SENTINELA-LOG-320", line);
    }

    [Fact]
    public async Task ResolveAsync_ToolsListJsonRpcError_LogsWithoutTheServerMessage()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { ToolsListErrorMessage = "SENTINELA-TOOLS-LIST-320" });
        var serverId = await SeedMcpServerAsync("Servidor tools/list", serverUrl);
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.All(logger.Lines, line => Assert.DoesNotContain("SENTINELA-TOOLS-LIST-320", line));
        Assert.Contains(logger.Lines, line => line.Contains("UnexpectedResponse"));
    }

    [Fact]
    public async Task ResolveAsync_NameNotFound_LogsHostUnreachableAndTheNetworkCategory()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(serverUrl, new FakeMcpServerConfig { ThrowOnSend = new HttpRequestException(HttpRequestError.NameResolutionError, "SENTINELA-DNS-320") });
        var serverId = await SeedMcpServerAsync("Servidor DNS", serverUrl);
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        var line = Assert.Single(logger.Lines);
        Assert.Contains("HostUnreachable", line);
        Assert.Contains("NameResolutionError", line);
        Assert.DoesNotContain("SENTINELA-DNS-320", line);
    }

    // A linha salva antes da regra, com espaço nas pontas, é aparada na leitura (D15): a
    // conexão vai à Url aparada. O servidor falso só responde na Url limpa.
    [Fact]
    public async Task ResolveAsync_SavedUrlWithEdgeSpaces_IsTrimmedOnRead()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var cleanUrl = UniqueServerUrl();
        var handler = new FakeMcpServerHttpMessageHandler();
        handler.ConfigureServer(cleanUrl, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
        var serverId = await SeedMcpServerAsync("Servidor Aparado", ((char)0x00A0) + cleanUrl + ((char)0x3000));
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Equal("Servidor_Aparado__search", Assert.Single(toolSet.Tools).Name);
    }

    [Fact]
    public async Task ResolveAsync_SavedUrlOutOfFormat_IsExcluded_WithoutRequest()
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var handler = new FakeMcpServerHttpMessageHandler();
        var serverId = await SeedMcpServerAsync("Servidor FTP", "ftp://mcp.exemplo.com/mcp");
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);
        var logger = new CapturingLogger<McpToolSetResolver>();

        await using var dbContext = CreateDbContext();
        await using var toolSet = await CreateResolver(handler, logger: logger).ResolveAsync(dbContext, agentId, CancellationToken.None);

        Assert.Empty(toolSet.Tools);
        Assert.Equal(0, handler.TotalRequestsReceived);
        Assert.Contains("não é http ou https", Assert.Single(logger.Lines));
    }

    private async Task<(Guid AgentId, ServiceProvider Provider)> SeedWithRealRegistrationAsync(
        string url,
        Dictionary<string, string[]> dns,
        Action<DestinationPolicyOptions>? configure,
        VersionSpy? spy = null,
        bool fakeDns = true)
    {
        var agentId = Guid.NewGuid();
        await SeedAgentAsync(agentId);
        var serverId = await SeedMcpServerAsync($"Servidor {Guid.NewGuid():N}", url);
        await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);

        var services = new ServiceCollection();
        McpTransportFactory.AddHttpClient(services);
        if (configure is not null)
        {
            services.Configure(configure);
        }

        if (fakeDns)
        {
            services.AddSingleton<DestinationResolver>((host, cancellationToken) =>
                dns.TryGetValue(host, out var addresses)
                    ? ValueTask.FromResult(addresses.Select(IPAddress.Parse).ToArray())
                    : new ValueTask<IPAddress[]>(Dns.GetHostAddressesAsync(host, cancellationToken)));
        }
        if (spy is not null)
        {
            services.AddHttpClient(McpTransportFactory.HttpClientName).AddHttpMessageHandler(() => new VersionSpy.Forwarder(spy));
        }

        return (agentId, services.BuildServiceProvider());
    }

    private static McpToolSetResolver RealResolver(ServiceProvider provider, ILogger<McpToolSetResolver> logger) =>
        new(
            new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey })),
            new McpTransportFactory(provider.GetRequiredService<IHttpClientFactory>()),
            logger);

    private sealed class VersionSpy
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<(Version Version, HttpVersionPolicy Policy)> _requests = new();

        public IReadOnlyList<(Version Version, HttpVersionPolicy Policy)> Requests => _requests.ToList();

        public sealed class Forwarder(VersionSpy spy) : DelegatingHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                spy._requests.Enqueue((request.Version, request.VersionPolicy));
                return base.SendAsync(request, cancellationToken);
            }
        }
    }

    private sealed class TestHandlerBuilder(IServiceProvider services) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = McpTransportFactory.HttpClientName;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }

    // Logger que guarda o texto que um provedor real escreveria: a mensagem
    // formatada e, quando há, a exceção inteira (ToString, com mensagem e pilha).
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        private readonly List<string> _lines = [];
        private readonly List<(EventId EventId, bool HasException)> _events = [];

        // O EventId e se havia exceção, por linha (change mcp-credencial-valor-validado): o
        // evento McpServerSavedCredentialRejected se afirma pelo nome, e "sem exceção" não se
        // lê na mensagem formatada.
        public IReadOnlyList<(EventId EventId, bool HasException)> Events
        {
            get
            {
                lock (_lines)
                {
                    return _events.ToList();
                }
            }
        }

        public IReadOnlyList<string> Lines
        {
            get
            {
                lock (_lines)
                {
                    return _lines.ToList();
                }
            }
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_lines)
            {
                _lines.Add(formatter(state, exception) + (exception is null ? string.Empty : Environment.NewLine + exception));
                _events.Add((eventId, exception is not null));
            }
        }
    }

    private async Task SeedFourServersAsync(Guid agentId, FakeMcpServerHttpMessageHandler handler)
    {
        await SeedAgentAsync(agentId);
        foreach (var index in Enumerable.Range(0, 4))
        {
            var url = UniqueServerUrl();
            handler.ConfigureServer(url, new FakeMcpServerConfig { AvailableTools = [new FakeMcpTool("search")] });
            var serverId = await SeedMcpServerAsync($"Servidor {index}", url);
            await SeedAgentMcpServerAsync(agentId, serverId, ["search"]);
        }
    }

    private static string UniqueServerUrl() => $"https://fake-mcp-{Guid.NewGuid():N}.test/mcp";

    private static McpToolSetResolver CreateResolver(FakeMcpServerHttpMessageHandler handler, string encryptionKey = EncryptionKey, ILogger<McpToolSetResolver>? logger = null)
    {
        var cipher = new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = encryptionKey }));
        var transportFactory = new McpTransportFactory(new SingleClientHttpClientFactory(new HttpClient(handler)));
        return new McpToolSetResolver(cipher, transportFactory, logger ?? NullLogger<McpToolSetResolver>.Instance);
    }

    private static string Encrypt(string plaintext) =>
        new AesGcmMcpCredentialCipher(Microsoft.Extensions.Options.Options.Create(new McpCryptoOptions { CredentialEncryptionKey = EncryptionKey })).Encrypt(plaintext);

    private AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql(fixture.Postgres.GetConnectionString()).Options);

    private async Task SeedAgentAsync(Guid agentId, string agentName = "Atendente", string instructions = "Responda com simpatia.")
    {
        var now = DateTimeOffset.UtcNow;
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agents ("Id", "Name", "Instructions", "Provider", "Model", "CreatedAt", "UpdatedAt")
             VALUES ({agentId}, {agentName}, {instructions}, {(string?)null}, {(string?)null}, {now}, {now})
             """);
    }

    private async Task<Guid> SeedMcpServerAsync(
        string name,
        string url,
        bool isActive = true,
        string authType = "None",
        string? encryptedCredential = null,
        string? authHeaderName = null)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO mcp_servers ("Id", "Name", "Description", "Url", "AuthType", "EncryptedCredential", "AuthHeaderName", "IsActive", "CreatedAt", "UpdatedAt")
             VALUES ({id}, {name}, {""}, {url}, {authType}, {encryptedCredential}, {authHeaderName}, {isActive}, {now}, {now})
             """);
        return id;
    }

    private async Task SeedAgentMcpServerAsync(Guid agentId, Guid mcpServerId, IReadOnlyList<string> allowedTools)
    {
        var allowedToolsJson = JsonSerializer.Serialize(allowedTools);
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO agent_mcp_servers ("AgentId", "McpServerId", allowed_tools)
             VALUES ({agentId}, {mcpServerId}, {allowedToolsJson}::jsonb)
             """);
    }

    private sealed class SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }
}
