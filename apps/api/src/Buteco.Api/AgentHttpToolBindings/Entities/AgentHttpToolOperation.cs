namespace Buteco.Api.AgentHttpToolBindings.Entities;

/// <summary>
/// Vínculo N:N entre <see cref="Buteco.Api.Agents.Entities.Agent"/> e
/// <see cref="Buteco.Api.HttpTools.Entities.HttpToolOperation"/> (change vinculo-agente-operacao, D1). Tabela
/// relacional própria, não lista em jsonb: as operações são catálogo persistido com id, e a seleção é o conjunto de
/// ids (D2 da #340; o contrário de <c>AgentMcpServer.AllowedTools</c>, que existe porque as tools MCP são
/// descobertas ao vivo). Não há linha "Ferramenta vinculada": ela é derivada (D4).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="FunctionName"/> é cópia do nome da função da operação e existe só para o índice único
/// <c>(AgentId, FunctionName)</c>, que é a garantia do banco contra a colisão de nome entre Ferramentas do mesmo
/// agente (D5 e D8). Ninguém o lê para responder: quem quer o nome lê a operação. Duas escritas o mantêm: o
/// <c>PUT /agents/{id}/http-tools</c>, que o copia da operação lida com <c>FOR SHARE</c>, e o renomear da operação,
/// que o atualiza na mesma transação, com a operação em <c>FOR UPDATE</c>.
/// </para>
/// <para>
/// Sem <c>HttpToolId</c>: a Ferramenta do vínculo é a da operação, e a colisão dentro da mesma Ferramenta já é
/// impossível pelo índice <c>(HttpToolId, FunctionName)</c> da operação.
/// </para>
/// </remarks>
public class AgentHttpToolOperation
{
    public Guid AgentId { get; private set; }

    public Guid OperationId { get; private set; }

    public string FunctionName { get; private set; } = null!;

    private AgentHttpToolOperation()
    {
    }

    public AgentHttpToolOperation(Guid agentId, Guid operationId, string functionName)
    {
        AgentId = agentId;
        OperationId = operationId;
        FunctionName = functionName;
    }
}
