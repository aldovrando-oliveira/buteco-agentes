using Buteco.Api.HttpTools.Connectivity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// O host do "Testar" da operação (change testar-operacao): a <see cref="ApiFactoryFixture"/> (banco próprio, copiado do
/// template, no servidor Postgres compartilhado; #354), com a guarda de destino aceitando loopback (o servidor falso de
/// linha bruta), o endpoint de token falso no client das Ferramentas e a captura de log.
/// </summary>
public sealed class HttpToolOperationTestFixture : ApiFactoryFixture
{
    public FakeOAuthTokenEndpointHandler TokenEndpoint { get; } = new();

    public IdentityIssuerLogCapture Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mcp:Destinations:AllowLoopback"] = "true",
        }));
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services =>
            services.AddHttpClient(HttpToolTokenTester.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => TokenEndpoint));
    }
}
