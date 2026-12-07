namespace Buteco.Api.OutboundAuth;

/// <summary>
/// Os headers de autenticação de uma requisição de saída (change autenticacao-de-saida-compartilhada,
/// D5): <c>Authorization: Bearer</c> com a credencial ou com o token obtido, o header customizado com o
/// valor cru, ou nenhum. O valor já passou pelas regras de entrada (<see cref="OutboundAuthHeaderRules"/>)
/// ou pela reconferência da linha salva, feita por quem chama.
/// </summary>
public static class OutboundAuthHeaders
{
    public static Dictionary<string, string>? For(OutboundAuthConfiguration auth, string? accessToken) =>
        auth.AuthType switch
        {
            OutboundAuthType.BearerToken => new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {auth.Credential}",
            },
            // O token recém-obtido (change mcp-autenticacao-oauth-client-credentials, D5 e D9). Passou
            // pela forma VCHAR (D8), o que fecha a injeção de header.
            OutboundAuthType.OAuthClientCredentials => new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {accessToken}",
            },
            // Valor cru, sem prefixo, e SEM Authorization: o SDK manda
            // AdditionalHeaders em toda requisição (POST, GET de stream, DELETE de
            // sessão, sonda server/discover; change mcp-autenticacao-header-customizado, V1).
            OutboundAuthType.CustomHeader => new Dictionary<string, string>
            {
                [auth.AuthHeaderName!] = auth.Credential!,
            },
            _ => null,
        };
}
