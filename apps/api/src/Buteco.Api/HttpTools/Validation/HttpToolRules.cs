using System.Text.Json;
using Buteco.Api.OutboundAuth;
using Buteco.OutboundDestinations;

namespace Buteco.Api.HttpTools.Validation;

/// <summary>
/// As regras de entrada da Ferramenta que não são de autenticação (change catalogo-de-ferramentas,
/// D1), e as mensagens que citam a Ferramenta. A autenticação vai por <see cref="OutboundAuthValidation"/>,
/// com <c>defaultSendResource: false</c> e <c>reserveMcpPrefix: false</c>.
/// </summary>
public static class HttpToolRules
{
    // Faixas decididas pelo dono em 06/12/2026 (design.md, D1): o timeout segura o
    // ConversationContextLock da conversa (R8 da #340); acima de 20.000 caracteres a resposta pesa
    // demais no contexto, e abaixo de 1.000 corta até um objeto JSON simples.
    public const int TimeoutMinSeconds = 1;
    public const int TimeoutMaxSeconds = 30;
    public const int ResponseMinCharacters = 1000;
    public const int ResponseMaxCharacters = 20000;

    public const string NameMissingMessage = "O nome da Ferramenta é obrigatório.";
    public const string BaseUrlMissingMessage = "A URL base da Ferramenta é obrigatória.";
    public const string CredentialMissingMessage = "A credencial é obrigatória para o tipo de autenticação informado.";
    public const string BaseUrlChangedCredentialMessage =
        "A URL base da Ferramenta mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outra URL base.";
    public const string SecretKeptElsewhereMessage =
        "Informe o client secret de novo: o secret salvo não é reaproveitado com outra URL base, outra URL de token ou outro cliente.";
    public const string TokenTestOnlyOAuthMessage = "O teste de token existe só para o tipo de autenticação OAuthClientCredentials.";

    // A V2 da #340 (advisory GHSA-3j3v-pm5v-5jqv): o destino é decisão do Admin.
    public const string DestinationChangeForbiddenTitle = "Só o Admin altera a URL base e a URL de token de uma Ferramenta.";
    public const string CreateForbiddenTitle = "Só o Admin cadastra uma Ferramenta.";
    public const string UnsavedTokenTestForbiddenTitle = "Só o Admin testa o token de uma configuração não salva.";

    public static string TimeoutOutOfRangeMessage =>
        $"O timeout padrão precisa ser um número inteiro de segundos, de {TimeoutMinSeconds} a {TimeoutMaxSeconds}.";

    public static string ResponseOutOfRangeMessage =>
        $"O limite da resposta precisa ser um número inteiro de caracteres, de {ResponseMinCharacters} a {ResponseMaxCharacters}.";

    public static string SavedConfigurationMessage(string field) =>
        $"A configuração OAuth salva desta Ferramenta não pode ser usada ({field}). Edite a Ferramenta e salve a configuração de novo. Nenhuma requisição foi feita.";

    public static void ValidateName(string? name, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = [NameMissingMessage];
        }
    }

    /// <summary>A URL base já aparada pela lista de <see cref="McpUrlRules.TrimEdges"/>.</summary>
    public static void ValidateBaseUrl(string baseUrl, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            errors["baseUrl"] = [BaseUrlMissingMessage];
        }
        else if (!McpUrlRules.IsAccepted(baseUrl))
        {
            errors["baseUrl"] = [McpUrlRules.InvalidUrlMessage];
        }
    }

    /// <summary>
    /// Um limite: ausente ou nulo devolve <c>null</c> (no cadastro vale o padrão; na edição, o gravado);
    /// número inteiro dentro da faixa devolve o número; qualquer outra coisa (fora da faixa, fração,
    /// texto) põe o erro no campo e devolve <c>null</c>.
    /// </summary>
    public static int? ReadLimit(JsonElement? raw, int min, int max, string field, string message, Dictionary<string, string[]> errors)
    {
        if (raw is not { } element || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value) && value >= min && value <= max)
        {
            return value;
        }

        errors[field] = [message];
        return null;
    }
}
