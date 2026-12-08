namespace Buteco.Api.Agents.Responses;

/// <summary>
/// Um item de <c>AgentResponse.HttpTools</c> (change vinculo-agente-operacao, D6): a Ferramenta e as operações dela
/// vinculadas ao agente, nunca vazio (uma Ferramenta só aparece por ter operação vinculada, D4). Só os campos com
/// consumidor (convenção 25): <see cref="Id"/> para a coluna "Agentes" do catálogo (#347) e o "Não vinculado" e o
/// contador da aba do agente (#349); <see cref="OperationIds"/> para as caixas e o "N de M" da #349. Nome, URL e
/// estado vêm de <c>GET /http-tools</c>, e o M de <c>GET /http-tools/{id}/operations</c>.
/// </summary>
public sealed record AgentHttpToolResponse(Guid Id, IReadOnlyList<Guid> OperationIds);
