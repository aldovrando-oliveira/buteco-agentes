using System.Text.Json;
using Buteco.OutboundDestinations;

namespace Buteco.Api.OutboundAuth;

/// <summary>Os campos OAuth do pedido, como chegaram (change autenticacao-de-saida-compartilhada, D3).</summary>
public sealed record OAuthInput(string? TokenUrl, string? ClientId, string? Scope, string? ClientAuthMethod, string? Audience, JsonElement? SendResource);

/// <summary>
/// A validação da autenticação de saída no cadastro, na edição e no teste não salvo (change
/// autenticacao-de-saida-compartilhada, D3): qual regra vale para qual tipo, com as chaves de erro e
/// as mensagens de hoje. O que é do cadastro (a Url dele, a credencial obrigatória no teste não salvo,
/// as mensagens que citam o cadastro) fica no endpoint dele.
/// </summary>
public static class OutboundAuthValidation
{
    // authType por nome de membro (D9); no CustomHeader, o nome do header e o valor
    // do token (D3); no BearerToken, o valor (#167). authHeaderName com outro tipo é ignorado (o
    // cadastro o grava nulo), não recusado. Credencial em branco não é checada
    // aqui: no cadastro a ausência vira o 400 de credencial obrigatória, e na
    // atualização significa "manter a atual". reserveMcpPrefix: o MCP reserva o prefixo Mcp- no nome
    // do header (o padrão, que mantém as chamadas dele como estavam); a Ferramenta passa false (change
    // catalogo-de-ferramentas, D7).
    public static void Validate(string? authTypeRaw, string? authHeaderName, string? credential, OAuthInput oauthInput, Dictionary<string, string[]> errors, bool defaultSendResource, out OutboundAuthType authType, out OAuthClientCredentialsSettings? oauth, bool reserveMcpPrefix = true)
    {
        oauth = null;
        if (!OutboundAuthHeaderRules.TryParseAuthType(authTypeRaw, out authType))
        {
            errors["authType"] = [OutboundAuthHeaderRules.InvalidAuthTypeMessage];
            return;
        }

        if (authType == OutboundAuthType.OAuthClientCredentials)
        {
            oauth = ValidateOAuth(oauthInput, credential, errors, defaultSendResource);
            return;
        }

        // O BearerToken passa pela MESMA regra de valor do CustomHeader (#167; change
        // mcp-credencial-valor-validado, D1): a credencial vai crua no valor de Authorization
        // depois de "Bearer ", e o SDK a copia com TryAddWithoutValidation, então um CR/LF nela
        // abre uma linha de header na requisição. O espaço nas pontas também é recusado: uma
        // regra só para credencial em header, e nenhum token68 (RFC 9110, §11.2) tem espaço.
        if (authType is not (OutboundAuthType.CustomHeader or OutboundAuthType.BearerToken))
        {
            return;
        }

        if (authType == OutboundAuthType.CustomHeader && OutboundAuthHeaderRules.ValidateHeaderName(authHeaderName, reserveMcpPrefix) is { } headerNameError)
        {
            errors["authHeaderName"] = [headerNameError];
        }

        if (!string.IsNullOrWhiteSpace(credential) && OutboundAuthHeaderRules.ValidateTokenValue(credential) is { } credentialError)
        {
            errors["credential"] = [credentialError];
        }
    }

    // Os campos do tipo OAuthClientCredentials (change mcp-autenticacao-oauth-client-credentials,
    // D7), com as mensagens do protótipo aprovado e sem o valor do secret. A URL de token é
    // aparada nas pontas pela lista da lib antes de validar e gravar, como a Url do servidor. Os
    // campos OAuth com outro tipo são ignorados e gravados nulos.
    private static OAuthClientCredentialsSettings? ValidateOAuth(OAuthInput input, string? credential, Dictionary<string, string[]> errors, bool defaultSendResource)
    {
        var tokenUrl = input.TokenUrl is null ? null : McpUrlRules.TrimEdges(input.TokenUrl);
        if (OAuthClientCredentialsRules.ValidateTokenUrl(tokenUrl) is { } tokenUrlError)
        {
            errors["oauthTokenUrl"] = [tokenUrlError];
        }

        if (OAuthClientCredentialsRules.ValidateClientId(input.ClientId) is { } clientIdError)
        {
            errors["oauthClientId"] = [clientIdError];
        }

        if (OAuthClientCredentialsRules.ValidateSecret(credential) is { } secretError)
        {
            errors["credential"] = [secretError];
        }

        if (OAuthClientCredentialsRules.ValidateScope(input.Scope) is { } scopeError)
        {
            errors["oauthScope"] = [scopeError];
        }

        if (!OAuthClientCredentialsRules.TryParseAuthMethod(input.ClientAuthMethod, out var method))
        {
            errors["oauthClientAuthMethod"] = [OAuthClientCredentialsRules.InvalidAuthMethodMessage];
        }

        if (OAuthClientCredentialsRules.ValidateAudience(input.Audience) is { } audienceError)
        {
            errors["oauthAudience"] = [audienceError];
        }

        // O padrão do envio do resource é de quem chama (change autenticacao-de-saida-compartilhada,
        // D3): true no MCP; false nas Ferramentas (#340).
        var sendResource = defaultSendResource;
        if (input.SendResource is { } sendResourceElement)
        {
            switch (sendResourceElement.ValueKind)
            {
                case JsonValueKind.True:
                    sendResource = true;
                    break;
                case JsonValueKind.False:
                    sendResource = false;
                    break;
                case JsonValueKind.Null:
                    break;
                default:
                    errors["oauthSendResource"] = [OAuthClientCredentialsRules.SendResourceInvalidMessage];
                    break;
            }
        }

        return errors.Count > 0 ? null : new OAuthClientCredentialsSettings(tokenUrl!, input.ClientId!, input.Scope, method, input.Audience, sendResource);
    }
}
