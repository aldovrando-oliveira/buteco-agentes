using Buteco.Api.Identity;
using Buteco.Api.Identity.Keys;
using Buteco.Api.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Server;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// As opções do servidor OpenIddict pelo registro real (<c>AddIdentityIssuer</c>), sem host, sem contêiner e sem
/// banco: cada <c>IConfigureOptions&lt;OpenIddictServerOptions&gt;</c> do registro aplicado, menos o configurer do anel,
/// que exigiria as chaves. O <c>AppDbContext</c> é registrado com uma connection string que nunca é aberta.
///
/// <para>
/// O que fica de fora: o <c>PostConfigure</c> do OpenIddict e qualquer configuração do servidor feita fora do
/// <c>AddIdentityIssuer</c> (o <c>Program.cs</c> não faz nenhuma). Veio da <c>TokenEntryStorageHandlerTests</c>, e passou
/// a ser dividida com a <c>IdentityTokenLifetimesTests</c> na change api-logica-pura-fora-do-conteiner (#385, D1).
/// </para>
/// </summary>
public static class IssuerServerOptionsComposition
{
    public static OpenIddictServerOptions WithoutKeyRing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(TestAuthentication.ConfigOverrides)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["PublicUrl:BaseUrl"] = ApiFactoryFixture.PublicBaseUrl })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql("Host=localhost"));
        services.AddIdentityIssuer(configuration);

        using var provider = services.BuildServiceProvider();
        var options = new OpenIddictServerOptions();
        foreach (var configurer in provider.GetServices<IConfigureOptions<OpenIddictServerOptions>>()
                     .Where(configurer => configurer is not IdentityKeyRingOptionsConfigurer))
        {
            configurer.Configure(options);
        }

        return options;
    }
}
