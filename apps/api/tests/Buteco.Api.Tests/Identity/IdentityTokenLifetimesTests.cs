using Buteco.Api.Identity;
using Buteco.Api.Tests.Support;
using OpenIddict.Server;

namespace Buteco.Api.Tests.Identity;

/// <summary>
/// As quatro durações de token do emissor saem de <see cref="IdentityTokenLifetimes"/> (spec
/// <c>identity-issuer-overview</c>, "As durações saem das mesmas constantes que o emissor usa";
/// design.md da change leitura-identidade-emissor, D6). As opções lidas são as que o registro real do
/// emissor compõe, e não as constantes de novo.
///
/// <para>
/// Sem host, sem contêiner e sem banco desde a change api-logica-pura-fora-do-conteiner (#385, D1): as
/// opções saem do <c>AddIdentityIssuer</c> pelo <see cref="IssuerServerOptionsComposition"/>. Uma
/// duração configurada fora do <c>AddIdentityIssuer</c> não seria vista; hoje não existe nenhuma.
/// </para>
/// </summary>
public class IdentityTokenLifetimesTests
{
    private static OpenIddictServerOptions Composed() => IssuerServerOptionsComposition.WithoutKeyRing();

    [Fact]
    public void AccessToken_IsTheConstant()
    {
        Assert.Equal(IdentityTokenLifetimes.AccessToken, Composed().AccessTokenLifetime);
    }

    [Fact]
    public void RefreshToken_IsTheConstant()
    {
        Assert.Equal(IdentityTokenLifetimes.RefreshToken, Composed().RefreshTokenLifetime);
    }

    [Fact]
    public void IdentityToken_IsTheConstant()
    {
        Assert.Equal(IdentityTokenLifetimes.IdentityToken, Composed().IdentityTokenLifetime);
    }

    [Fact]
    public void AuthorizationCode_IsTheConstant()
    {
        Assert.Equal(IdentityTokenLifetimes.AuthorizationCode, Composed().AuthorizationCodeLifetime);
    }
}
