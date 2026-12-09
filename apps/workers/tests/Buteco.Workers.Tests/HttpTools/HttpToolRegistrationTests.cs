using System.Text.Json;
using Buteco.Workers.Http;
using Buteco.Workers.HttpTools;
using Buteco.Workers.HttpTools.Security;
using Buteco.Workers.OutboundAuth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Buteco.Workers.Tests.HttpTools;

/// <summary>
/// O registro de produção dos dois clients das Ferramentas (change execucao-de-ferramentas, D7; 5.1), o client de
/// token próprio pelo alvo (D7, G74), e a checagem de boot da chave (D2): os quatro cenários, inclusive o
/// <c>appsettings.Development.json</c> versionado.
/// </summary>
public class HttpToolRegistrationTests
{
    [Theory]
    [InlineData(HttpToolHttpClients.ExecutionClientName)]
    [InlineData(HttpToolHttpClients.OAuthTokenClientName)]
    public void EachClient_InTheProductionRegistration_HasTheGuard_NoProxy_NoRedirect_AndTheConnectTimeout(string name)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        HttpToolHttpClients.Add(services);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(name);
        var builder = new TestHandlerBuilder(provider, name);
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        var handler = Assert.IsType<SocketsHttpHandler>(builder.PrimaryHandler);
        Assert.NotNull(handler.ConnectCallback);
        Assert.False(handler.UseProxy);
        Assert.False(handler.AllowAutoRedirect);
        Assert.Equal(OutboundConnectTimeout.Value, handler.ConnectTimeout);
        Assert.Equal(Timeout.InfiniteTimeSpan, provider.GetRequiredService<IHttpClientFactory>().CreateClient(name).Timeout);
    }

    [Fact]
    public void ToolOAuthTarget_UsesTheToolTokenClient_AndTheToolCatalog()
    {
        var tool = (Buteco.Workers.HttpTools.Entities.HttpTool)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Buteco.Workers.HttpTools.Entities.HttpTool));
        var configuration = new OAuthClientCredentialsConfiguration("https://api.test", "https://auth.test/token", "c", null, OAuthClientAuthMethod.ClientSecretBasic, null, true);

        var target = HttpToolOAuthTargets.From(tool, configuration);

        Assert.Equal("HttpToolOAuthToken", target.TokenHttpClientName);
        Assert.Equal("HttpTool", target.Key.Catalog);
        Assert.NotEqual(OAuthTokenClient.HttpClientName, target.TokenHttpClientName);
    }

    [Fact]
    public void McpTarget_KeepsTheMcpTokenClient() =>
        Assert.Equal("McpOAuthToken", new OAuthTarget(new OAuthTargetKey("McpServer", Guid.NewGuid()),
            new OAuthClientCredentialsConfiguration("https://mcp.test", "https://auth.test/token", "c", null, OAuthClientAuthMethod.ClientSecretBasic, null, true),
            "impressao").TokenHttpClientName);

    private const string McpKey = "NtxqjqnKG3sqy52PFRh/SGk573bsE9TrDtKOsDiR8uc=";

    [Fact]
    public void MissingKey_FailsTheBoot_NamingTheKey()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => HttpToolCredentialKeyStartupValidation.Validate(null, McpKey));
        Assert.Contains("HttpTools:CredentialEncryptionKey", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void KeyOfTheWrongSize_FailsTheBoot_NamingTheKey()
    {
        var sixteen = Convert.ToBase64String(new byte[16]);
        var failure = Assert.Throws<InvalidOperationException>(() => HttpToolCredentialKeyStartupValidation.Validate(sixteen, McpKey));
        Assert.Contains("HttpTools:CredentialEncryptionKey", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void KeyEqualToTheMcpKey_FailsTheBoot_NamingBothKeys_WithoutTheValue()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => HttpToolCredentialKeyStartupValidation.Validate(McpKey, McpKey));
        Assert.Contains("HttpTools:CredentialEncryptionKey", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Mcp:CredentialEncryptionKey", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(McpKey, failure.Message, StringComparison.Ordinal);
    }

    // A composição de desenvolvimento: a chave do appsettings.Development.json versionado do worker passa na checagem e é
    // a MESMA do apps/api (senão o worker não decifraria o que o apps/api cifrou). Lê o arquivo do apps/api: leitura
    // cruzada, alcançada pelo acréscimo A5 do scripts/selecionar-testes.py (docs/development.md).
    [Fact]
    public void VersionedDevelopmentSettings_PassTheCheck_WithTheSameKeyAsTheApi()
    {
        var root = FindRepositoryRoot();
        var worker = ReadKey(Path.Combine(root, "apps/workers/src/Buteco.Workers/appsettings.Development.json"));
        var api = ReadKey(Path.Combine(root, "apps/api/src/Buteco.Api/appsettings.Development.json"));

        HttpToolCredentialKeyStartupValidation.Validate(worker, mcpKey: null);
        Assert.Equal(api, worker);
    }

    private static string? ReadKey(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return document.RootElement.GetProperty("HttpTools").GetProperty("CredentialEncryptionKey").GetString();
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Packages.props")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }

    private sealed class TestHandlerBuilder(IServiceProvider services, string name) : HttpMessageHandlerBuilder
    {
        public override string? Name { get; set; } = name;

        public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override IServiceProvider Services { get; } = services;

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}
