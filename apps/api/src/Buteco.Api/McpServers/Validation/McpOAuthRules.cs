using Buteco.Api.McpServers.Entities;

namespace Buteco.Api.McpServers.Validation;

/// <summary>
/// As regras da configuração <c>OAuthClientCredentials</c> (change
/// mcp-autenticacao-oauth-client-credentials, D7), com as mensagens do protótipo aprovado. Nenhuma
/// mensagem carrega o valor do secret, nem o de uma URL com userinfo. A revalidação da linha salva
/// (<see cref="SavedConfigurationProblem"/>) é separada: ela roda antes de qualquer pedido, nos
/// caminhos que conectam a partir do banco.
/// </summary>
public static class McpOAuthRules
{
    public const string TokenUrlMissingMessage = "Informe a URL de token do servidor de autorização.";
    public const string TokenUrlHttpsMessage = "A URL de token precisa começar com https://.";
    public const string TokenUrlFragmentMessage = "A URL de token não pode ter fragmento (#).";
    public const string TokenUrlUserInfoMessage = "A URL de token não pode ter usuário e senha. Informe o client id e o secret nos campos abaixo.";
    public const string ClientIdMissingMessage = "Informe o client id emitido pelo serviço.";
    public const string ClientIdInvalidMessage = "O client id só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim.";
    public const string SecretMissingMessage = "O client secret é obrigatório para o tipo de autenticação informado.";
    public const string SecretKeptElsewhereMessage = "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente.";
    public const string SecretInvalidCharactersMessage = "O client secret só pode ter caracteres ASCII visíveis ou espaço, sem quebra de linha nem caractere de controle.";
    public const string SecretEdgeSpaceMessage = "O client secret não pode começar nem terminar com espaço.";
    public const string ScopeInvalidMessage = "O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço.";
    public const string AudienceInvalidMessage = "A audience só pode ter caracteres ASCII visíveis ou espaço, sem espaço no início ou no fim.";
    public const string SendResourceInvalidMessage = "O envio do parâmetro resource precisa ser true ou false.";

    public static string InvalidAuthMethodMessage =>
        $"A forma de autenticação do cliente é inválida. Valores aceitos: {string.Join(", ", Enum.GetNames<McpOAuthClientAuthMethod>())}.";

    /// <summary>A URL de token: absoluta, https, sem userinfo, sem fragmento; a query é aceita (D7).</summary>
    public static string? ValidateTokenUrl(string? tokenUrl)
    {
        if (string.IsNullOrWhiteSpace(tokenUrl))
        {
            return TokenUrlMissingMessage;
        }

        if (!Uri.TryCreate(tokenUrl, UriKind.Absolute, out var uri) || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            return TokenUrlHttpsMessage;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return TokenUrlUserInfoMessage;
        }

        // Uri.Fragment fica vazio com um "#" sozinho no fim; o texto informado decide.
        if (tokenUrl.Contains('#'))
        {
            return TokenUrlFragmentMessage;
        }

        return null;
    }

    public static string? ValidateClientId(string? clientId)
    {
        if (string.IsNullOrEmpty(clientId) || clientId.Trim().Length == 0)
        {
            return ClientIdMissingMessage;
        }

        return IsVisibleAsciiWithoutEdgeSpace(clientId) ? null : ClientIdInvalidMessage;
    }

    /// <summary>O secret informado. Ausente não é checado aqui: o cadastro, o teste e a edição decidem.</summary>
    public static string? ValidateSecret(string? secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return null;
        }

        if (secret.Any(character => character is < ' ' or > '~'))
        {
            return SecretInvalidCharactersMessage;
        }

        return secret[0] == ' ' || secret[^1] == ' ' ? SecretEdgeSpaceMessage : null;
    }

    /// <summary>Um ou mais scope-token de NQCHAR (RFC 6749 §3.3 e A.4), separados por um espaço.</summary>
    public static string? ValidateScope(string? scope)
    {
        if (scope is null)
        {
            return null;
        }

        var tokens = scope.Split(' ');
        return scope.Length > 0 && tokens.All(token => token.Length > 0 && token.All(IsNqChar)) ? null : ScopeInvalidMessage;
    }

    public static string? ValidateAudience(string? audience)
    {
        if (audience is null)
        {
            return null;
        }

        return audience.Length > 0 && IsVisibleAsciiWithoutEdgeSpace(audience) ? null : AudienceInvalidMessage;
    }

    /// <summary>Nome de membro, sem diferenciar caixa (a regra do authType, D9 da #160). Ausente vale o padrão.</summary>
    public static bool TryParseAuthMethod(string? raw, out McpOAuthClientAuthMethod method)
    {
        method = McpOAuthClientAuthMethod.ClientSecretBasic;
        if (raw is null)
        {
            return true;
        }

        var name = Enum.GetNames<McpOAuthClientAuthMethod>()
            .FirstOrDefault(member => string.Equals(member, raw, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return false;
        }

        method = Enum.Parse<McpOAuthClientAuthMethod>(name);
        return true;
    }

    /// <summary>
    /// A linha salva antes de pedir o token (D7): URL de token, client id e método. Devolve o NOME do
    /// campo que falhou, nunca o valor, ou <c>null</c>. O banco é fonte que nenhum app controla.
    /// </summary>
    public static string? SavedConfigurationProblem(string? tokenUrl, string? clientId, McpOAuthClientAuthMethod? method)
    {
        if (ValidateTokenUrl(tokenUrl) is not null)
        {
            return "oauthTokenUrl";
        }

        if (string.IsNullOrEmpty(clientId))
        {
            return "oauthClientId";
        }

        return method is { } known && Enum.IsDefined(known) ? null : "oauthClientAuthMethod";
    }

    public static string SavedConfigurationMessage(string field) =>
        $"A configuração OAuth salva para este servidor não pode ser usada ({field}). Edite o servidor e salve a configuração de novo. Nenhuma requisição foi feita.";

    private static bool IsVisibleAsciiWithoutEdgeSpace(string value) =>
        value.All(character => character is >= ' ' and <= '~') && value[0] != ' ' && value[^1] != ' ';

    // NQCHAR = %x21 / %x23-5B / %x5D-7E: o ASCII visível menos " e \.
    private static bool IsNqChar(char character) =>
        character is (char)0x21 or (>= (char)0x23 and <= (char)0x5B) or (>= (char)0x5D and <= (char)0x7E);
}
