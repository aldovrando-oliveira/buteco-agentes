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

    // A guarda de destino recusou o endereço antes de abrir o socket (change
    // mcp-destino-das-requisicoes, D2, D4 e D9). Nenhuma requisição foi feita.
    DestinationBlocked,

    // O servidor respondeu com status de 300 a 399; redirect não é seguido (D7, V15).
    RedirectRefused,

    // O servidor respondeu com outro status de erro, ou recusou o handshake do protocolo
    // (D8, D9). Antes saía como HostUnreachable, que a tela explica como "a URL não
    // respondeu" (convenção 13).
    UnexpectedResponse,
}
