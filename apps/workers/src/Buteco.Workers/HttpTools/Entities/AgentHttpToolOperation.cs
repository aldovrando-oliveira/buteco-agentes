namespace Buteco.Workers.HttpTools.Entities;

/// <summary>
/// Espelho somente-leitura de <c>agent_http_tool_operations</c>, gravada pelo apps/api (#344; change
/// execucao-de-ferramentas, D1). A coluna <c>FunctionName</c> é cópia para o índice único do apps/api e
/// está no modelo só como propriedade-sombra (para o espelho das migrações): a execução lê o nome da
/// OPERAÇÃO, e uma propriedade aqui convidaria a usar a cópia.
/// </summary>
public class AgentHttpToolOperation
{
    public Guid AgentId { get; private set; }

    public Guid OperationId { get; private set; }

    private AgentHttpToolOperation()
    {
    }
}
