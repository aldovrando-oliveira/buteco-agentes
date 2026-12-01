using System.Collections.Concurrent;
using System.Net;
using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.OAuth;
using Buteco.OutboundDestinations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Como <see cref="McpConnectionTestFixture"/>, mas SEM trocar o handler primário do cliente
/// do <see cref="McpConnectionTester"/>: vale o registro real do <c>Program.cs</c>, com a
/// guarda de destino (change mcp-destino-das-requisicoes, D2). O DNS é trocado por
/// <see cref="Dns"/> (só os nomes registrados; os demais vão ao DNS real), e um handler
/// espião antes do primário registra a versão HTTP pedida (V16, G15).
/// </summary>
public class McpDestinationFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("buteco_agents_mcp_destination_test")
        .WithUsername("buteco")
        .WithPassword("buteco_test_password")
        .Build();

    public ConcurrentDictionary<string, string[]> Dns { get; } = new(StringComparer.OrdinalIgnoreCase);

    public VersionSpyHandler VersionSpy { get; } = new();

    /// <summary>Sobrescritas de Mcp:Destinations; a base fica com as do Development.</summary>
    protected virtual IReadOnlyDictionary<string, string?> DestinationOverrides => new Dictionary<string, string?>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
            config.AddInMemoryCollection(DestinationOverrides);
        });

        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (dbContextDescriptor is not null)
            {
                services.Remove(dbContextDescriptor);
            }

            services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(_postgres.GetConnectionString()));

            services.AddSingleton<DestinationResolver>((host, cancellationToken) =>
                Dns.TryGetValue(host, out var addresses)
                    ? ValueTask.FromResult(addresses.Select(IPAddress.Parse).ToArray())
                    : new ValueTask<IPAddress[]>(System.Net.Dns.GetHostAddressesAsync(host, cancellationToken)));

            services.AddHttpClient(McpConnectionTester.HttpClientName).AddHttpMessageHandler(() => new VersionSpyHandler.Forwarder(VersionSpy));

            // O endpoint de token do tipo OAuth (change mcp-autenticacao-oauth-client-credentials,
            // 5.7 e 5.8): o host TokenHost responde antes do handler primário, que continua o de
            // produção (a guarda de destino). Qualquer outro host passa pela guarda.
            services.AddHttpClient(McpOAuthTokenClient.HttpClientName).AddHttpMessageHandler(() => new TokenShortCircuit());
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        TestAuthentication.AttachPanelToken(client, Services);
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        await _postgres.StartAsync();

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();

        await Services.GetRequiredService<IdentityKeyRing>().EnsureLoadedAsync(CancellationToken.None);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }
}

/// <summary>As duas opções desligadas: loopback e rede privada recusados (D10).</summary>
public sealed class McpRestrictedDestinationFixture : McpDestinationFixture
{
    protected override IReadOnlyDictionary<string, string?> DestinationOverrides => new Dictionary<string, string?>
    {
        ["Mcp:Destinations:AllowLoopback"] = "false",
        ["Mcp:Destinations:AllowPrivateNetwork"] = "false",
    };
}

/// <summary>Registra a versão e a política de cada requisição que chega ao handler primário.</summary>
public sealed class VersionSpyHandler
{
    private readonly ConcurrentQueue<(Version Version, HttpVersionPolicy Policy)> _requests = new();

    public IReadOnlyList<(Version Version, HttpVersionPolicy Policy)> Requests => _requests.ToList();

    public void Clear() => _requests.Clear();

    public sealed class Forwarder(VersionSpyHandler spy) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            spy._requests.Enqueue((request.Version, request.VersionPolicy));
            return base.SendAsync(request, cancellationToken);
        }
    }
}

/// <summary>Responde um token Bearer para o host <see cref="Host"/>, e entrega o resto ao handler primário.</summary>
public sealed class TokenShortCircuit : DelegatingHandler
{
    public const string Host = "token-falso.teste";
    public const string Token = "token-do-destino";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        request.RequestUri!.Host == Host
            ? Task.FromResult(FakeOAuthTokenEndpointHandler.Json(System.Net.HttpStatusCode.OK, $$"""{"access_token":"{{Token}}","token_type":"Bearer","expires_in":3600}"""))
            : base.SendAsync(request, cancellationToken);
}
