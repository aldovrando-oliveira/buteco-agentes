using Buteco.Api.McpServers.Responses;

namespace Buteco.Api.McpServers.Commands.UpdateMcpServer;

/// <summary>
/// Sinal neutro devolvido pelo handler — sem nenhuma referência a
/// <c>Microsoft.AspNetCore.Http.HttpResults</c> (mesmo padrão de
/// <c>UpdateAgentResult</c>). <see cref="MissingCredential"/> cobre o caso
/// em que a atualização deixaria o registro com <c>AuthType != None</c> e
/// nenhuma credencial (nem uma nova enviada, nem uma já persistida) —
/// mesma regra de "BearerToken exige credencial" já aplicada no cadastro,
/// estendida para o estado final da atualização.
/// </summary>
public sealed record UpdateMcpServerResult(McpServerResponse? McpServer, bool Found, bool MissingCredential, MissingCredentialReason MissingCredentialReason = MissingCredentialReason.Missing)
{
    public static UpdateMcpServerResult NotFound() => new(null, Found: false, MissingCredential: false);

    public static UpdateMcpServerResult CredentialMissing(MissingCredentialReason reason) => new(null, Found: true, MissingCredential: true, reason);

    public static UpdateMcpServerResult Success(McpServerResponse mcpServer) => new(mcpServer, Found: true, MissingCredential: false);
}

/// <summary>
/// Por que a atualização ficou sem credencial (change mcp-edicao-servidor-url, D3
/// e D6). <see cref="Missing"/> cobre a troca de tipo e a saída de None, que já
/// tinham a mensagem genérica; <see cref="UrlChanged"/> é o tipo mantido com a URL
/// mudada.
/// </summary>
public enum MissingCredentialReason
{
    Missing,
    UrlChanged,
}
