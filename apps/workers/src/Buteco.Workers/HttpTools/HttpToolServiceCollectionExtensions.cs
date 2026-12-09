using Buteco.Workers.HttpTools.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// O registro de produção das Ferramentas no worker (change execucao-de-ferramentas, D2, D3, D7): a chave e a cifra,
/// os dois clients nomeados, o invocador e o resolvedor de verdade. O <c>Program.cs</c> e os testes que montam o
/// host chamam ESTA função, para o teste resolver o <c>AgentExecutionService</c> com o mesmo registro de produção
/// (e não com uma cópia). O cache de token OAuth é do processo e dividido com o MCP: fica no <c>Program.cs</c>.
/// </summary>
public static class HttpToolServiceCollectionExtensions
{
    public static IServiceCollection AddHttpTools(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<HttpToolCryptoOptions>(configuration.GetSection(HttpToolCryptoOptions.SectionName));
        services.AddSingleton<IHttpToolCredentialCipher, AesGcmHttpToolCredentialCipher>();
        HttpToolHttpClients.Add(services);
        services.AddSingleton<HttpToolInvoker>();
        services.AddSingleton<IHttpToolSetResolver, HttpToolSetResolver>();
        return services;
    }
}
