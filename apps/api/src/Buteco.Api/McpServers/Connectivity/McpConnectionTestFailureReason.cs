using System.Text.Json.Serialization;

namespace Buteco.Api.McpServers.Connectivity;

[JsonConverter(typeof(JsonStringEnumConverter<McpConnectionTestFailureReason>))]
public enum McpConnectionTestFailureReason
{
    HostUnreachable,
    CredentialRejected,

    // IMcpCredentialCipher.Decrypt lançou ao ler a credencial persistida —
    // tipicamente a chave de criptografia configurada mudou desde que a
    // credencial foi salva (ver Decision 2 do design.md da change
    // backend-mcp-catalogo-vinculo). Causa é local, distinta de
    // CredentialRejected (que é rejeição reportada pelo próprio servidor MCP).
    CredentialDecryptionFailed,
    Unknown,

    // A credencial persistida decifrou, mas tem caractere fora de 0x20–0x7E e não pode ir num
    // header (#167; change mcp-credencial-valor-validado, D2 e D3). Causa local, como a de
    // CredentialDecryptionFailed, e distinta de CredentialRejected: nenhuma requisição foi
    // feita, e a ação é informar a credencial de novo. Só sai de uma linha salva; a entrada nova
    // é recusada antes, com 400. O nome é contrato com o apps/frontend
    // (McpFailureReasonWireAgreementTests).
    SavedCredentialInvalid,

    // A guarda de destino recusou o endereço antes de abrir o socket (change
    // mcp-destino-das-requisicoes, D2, D4 e D9). Nenhuma requisição foi feita.
    DestinationBlocked,

    // O servidor respondeu com status de 300 a 399; redirect não é seguido (D7, V15).
    RedirectRefused,

    // O servidor respondeu com outro status de erro, ou recusou o handshake do protocolo
    // (D8, D9). Antes saía como HostUnreachable, que a tela explica como "a URL não
    // respondeu" (convenção 13).
    UnexpectedResponse,

    // Os seis motivos do tipo OAuthClientCredentials (change
    // mcp-autenticacao-oauth-client-credentials, D12). Os cinco primeiros são falhas do pedido de
    // token, e com eles nenhuma requisição chega ao servidor MCP.
    //
    // A guarda de destino recusou o endereço da URL de token antes de qualquer socket.
    TokenEndpointBlocked,
    // O endpoint de token não respondeu, não respondeu em 5 s, ou respondeu 408, 429 ou 5xx.
    TokenEndpointUnavailable,
    // O servidor de autorização recusou o cliente: invalid_client, ou 401 sem código.
    OAuthClientRejected,
    // O servidor de autorização recusou o pedido (os demais 4xx, exceto 408 e 429).
    TokenRequestRejected,
    // O endpoint respondeu sem um token utilizável (2xx inválido, ou 3xx não seguido).
    TokenResponseInvalid,
    // O token foi obtido, e o servidor MCP respondeu 401 ou 403 a ele.
    AccessTokenRejected,
}
