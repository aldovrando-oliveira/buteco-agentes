using System.Security.Cryptography;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.Identity;
using Buteco.Api.McpServers.Security;
using Buteco.Api.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// A checagem de boot da chave da credencial das Ferramentas (change catalogo-de-ferramentas, D8;
/// convenção 8; R9 da #342): ausente, fora do formato ou igual a outra chave de cifra derruba o boot
/// nomeando a chave, sem valor nenhum na mensagem. O último caso sobe a composição real: remover a
/// chamada do Program.cs o faz reprovar.
/// </summary>
public class HttpToolCredentialKeyStartupValidationTests
{
    private static readonly string Valid = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly string Mcp = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly string Signing = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly string TwoFactor = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void ADistinctKey_Passes()
    {
        using var host = BuildHost(Valid);

        Assert.Null(Record.Exception(host.ValidateHttpToolCredentialKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AMissingKey_FailsNamingIt(string? key)
    {
        using var host = BuildHost(key);

        var exception = Assert.Throws<InvalidOperationException>(host.ValidateHttpToolCredentialKey);

        Assert.Contains("HttpTools:CredentialEncryptionKey", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("isto-nao-e-base64-e-nao-pode-vazar")]
    [InlineData("AAECAwQFBgcICQoLDA0ODw==")]
    public void AKeyOutOfTheFormat_FailsNamingIt_WithoutTheValue(string key)
    {
        using var host = BuildHost(key);

        var exception = Assert.Throws<InvalidOperationException>(host.ValidateHttpToolCredentialKey);

        Assert.Contains("HttpTools:CredentialEncryptionKey", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(key, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Mcp:CredentialEncryptionKey")]
    [InlineData("Identity:SigningKeyEncryptionKey")]
    [InlineData("Identity:TwoFactorEncryptionKey")]
    public void AKeyEqualToAnotherOne_FailsNamingBoth_WithoutTheValue(string other)
    {
        var same = other switch
        {
            "Mcp:CredentialEncryptionKey" => Mcp,
            "Identity:SigningKeyEncryptionKey" => Signing,
            _ => TwoFactor,
        };
        using var host = BuildHost(same);

        var exception = Assert.Throws<InvalidOperationException>(host.ValidateHttpToolCredentialKey);

        Assert.Contains($"HttpTools:CredentialEncryptionKey é igual a {other}", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(same, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RealComposition_WithTheKeyEqualToTheMcpKey_FailsToStart()
    {
        using var factory = new Factory(new()
        {
            ["PublicUrl:BaseUrl"] = ApiFactoryFixture.PublicBaseUrl,
            ["Mcp:CredentialEncryptionKey"] = Mcp,
            ["HttpTools:CredentialEncryptionKey"] = Mcp,
        });

        var exception = Record.Exception(() => _ = factory.Services);

        Assert.NotNull(exception);
        Assert.Contains("HttpTools:CredentialEncryptionKey é igual a Mcp:CredentialEncryptionKey", Flatten(exception), StringComparison.Ordinal);
    }

    [Fact]
    public void RealComposition_WithoutTheKey_FailsToStart()
    {
        using var factory = new Factory(new()
        {
            ["PublicUrl:BaseUrl"] = ApiFactoryFixture.PublicBaseUrl,
            ["HttpTools:CredentialEncryptionKey"] = "",
        });

        var exception = Record.Exception(() => _ = factory.Services);

        Assert.NotNull(exception);
        Assert.Contains("HttpTools:CredentialEncryptionKey não configurado", Flatten(exception), StringComparison.Ordinal);
    }

    private static IHost BuildHost(string? key)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.Configure<HttpToolCryptoOptions>(options => options.CredentialEncryptionKey = key);
        builder.Services.Configure<McpCryptoOptions>(options => options.CredentialEncryptionKey = Mcp);
        builder.Services.Configure<IdentityIssuerOptions>(options =>
        {
            options.SigningKeyEncryptionKey = Signing;
            options.TwoFactorEncryptionKey = TwoFactor;
        });
        return builder.Build();
    }

    private static string Flatten(Exception exception) =>
        exception.InnerException is null ? exception.Message : $"{exception.Message} {Flatten(exception.InnerException)}";

    private sealed class Factory(Dictionary<string, string?> overrides) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(TestAuthentication.ConfigOverrides);
                config.AddInMemoryCollection(overrides);
            });
    }
}
