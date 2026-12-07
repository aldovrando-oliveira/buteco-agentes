using Buteco.OutboundDestinations;

namespace Buteco.Api.OutboundAuth;

/// <summary>
/// O que a regra da credencial lê de um cadastro com autenticação de saída: o tipo e os campos que
/// identificam o destino do segredo (change autenticacao-de-saida-compartilhada, D4). Os campos OAuth
/// ficam nulos nos outros tipos.
/// </summary>
public sealed record CredentialDestination(OutboundAuthType AuthType, string? Url, string? OAuthTokenUrl, string? OAuthClientId);

/// <summary>O motivo da decisão e se a credencial salva é limpa.</summary>
public readonly record struct CredentialBindingDecision(CredentialClearReason Reason, bool ClearsCredential);

/// <summary>
/// A credencial salva está vinculada ao tipo e ao destino para os quais foi informada (changes
/// mcp-autenticacao-header-customizado D4, mcp-edicao-servidor-url D1 a D3 e #316,
/// mcp-autenticacao-oauth-client-credentials D6 e D-1, mcp-url-credencial-por-papel D1 e #324;
/// extraída da entidade pela change autenticacao-de-saida-compartilhada, D4). Quem decide é esta
/// função; quem guarda o estado é a entidade do cadastro.
/// </summary>
public static class OutboundCredentialBinding
{
    // A credencial é limpa sempre que o tipo MUDA, e não só quando ele vai para None: um token
    // digitado para Authorization: Bearer, mandado cru num header customizado (ou o inverso),
    // falharia como "credencial rejeitada" sem pista de que o valor era do tipo anterior.
    //
    // Com o tipo mantido, qualquer mudança do destino limpa a credencial. "Destino" é a Url; no
    // OAuthClientCredentials, também a URL de token e o client id, os campos que mudam para onde
    // vai o secret ou o token obtido com ele. Escopo, audiência, envio do resource e método não
    // entram. A comparação é de texto (Differs).
    //
    // A troca de tipo tem precedência sobre a do destino: ela já exige a credencial, e é a causa
    // mais forte. Com keepWhenDestinationChanges (o Admin pelo papel gravado, decidido antes de
    // chegar aqui), o destino mudado com o tipo mantido mantém a credencial (UrlChangedKept). A
    // troca de tipo e a ida para None não leem a política, para nenhum papel.
    public static CredentialBindingDecision Decide(CredentialDestination previous, CredentialDestination informed, bool keepWhenDestinationChanges)
    {
        var authTypeChanged = informed.AuthType != previous.AuthType;
        var destinationChanged = Differs(previous.Url, informed.Url);
        if (!authTypeChanged && informed.AuthType == OutboundAuthType.OAuthClientCredentials)
        {
            destinationChanged = destinationChanged || Differs(previous.OAuthTokenUrl, informed.OAuthTokenUrl) || Differs(previous.OAuthClientId, informed.OAuthClientId);
        }

        if (authTypeChanged || informed.AuthType == OutboundAuthType.None)
        {
            return new(authTypeChanged ? CredentialClearReason.TypeChanged : CredentialClearReason.None, ClearsCredential: true);
        }

        if (destinationChanged)
        {
            return keepWhenDestinationChanges
                ? new(CredentialClearReason.UrlChangedKept, ClearsCredential: false)
                : new(CredentialClearReason.UrlChanged, ClearsCredential: true);
        }

        return new(CredentialClearReason.None, ClearsCredential: false);
    }

    /// <summary>
    /// O valor fixo secreto de uma operação da Ferramenta (V7 da #340) na troca da URL base: a mesma regra
    /// da credencial, inclusive a exceção do Admin da #324 (change operacoes-de-ferramenta, D6; decisão do
    /// dono em 07/12/2026). O segredo é credencial guardada num parâmetro (<c>?api_key=</c>) e vai para a
    /// URL base, então o destino dele é só a URL base, comparada por <see cref="Differs"/>; URL de token e
    /// client id do OAuth não o mudam. Mantém com o destino igual; com o destino trocado, só com a política
    /// de manter, que é a do Admin pelo papel gravado.
    /// </summary>
    public static bool KeepsFixedSecrets(string? previousUrl, string? informedUrl, bool keepWhenDestinationChanges) =>
        !Differs(previousUrl, informedUrl) || keepWhenDestinationChanges;

    /// <summary>
    /// A comparação de qualquer dos campos de destino: ordinal, depois de aparar as pontas pela lista
    /// da lib nos dois lados (change mcp-destino-das-requisicoes, D15). A linha persistida pode ser
    /// anterior à regra, por isso os dois lados. Trocar por <c>Trim()</c> sem argumento reprova o caso
    /// U+0085 dos testes. Pública para o handler saber quais campos mudaram (D-1), sem uma segunda regra.
    /// </summary>
    public static bool Differs(string? persisted, string? informed) =>
        !string.Equals(McpUrlRules.TrimEdges(persisted), McpUrlRules.TrimEdges(informed), StringComparison.Ordinal);
}
