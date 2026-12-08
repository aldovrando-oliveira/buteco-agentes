using Npgsql;

namespace Buteco.Api.AgentHttpToolBindings;

/// <summary>Uma operação do conjunto, com o que a mensagem de colisão precisa.</summary>
public sealed record HttpToolFunctionEntry(Guid OperationId, string FunctionName, Guid HttpToolId, string HttpToolName);

/// <summary>Um nome de função repetido entre Ferramentas diferentes do mesmo conjunto.</summary>
public sealed record HttpToolFunctionNameCollision(string FunctionName, IReadOnlyList<(Guid Id, string Name)> HttpTools);

/// <summary>Um agente afetado por um renomeio, com a Ferramenta com que colide.</summary>
public sealed record HttpToolRenameCollision(Guid AgentId, string AgentName, Guid HttpToolId, string HttpToolName);

/// <summary>
/// A colisão de nome de função entre Ferramentas do mesmo agente (change vinculo-agente-operacao, D5). Quem recusa é
/// o índice único <see cref="IndexName"/>, e só ele: aqui ficam o reconhecimento da violação e as mensagens, montadas
/// depois dela. Não há conferência prévia, de propósito: ela mascararia o índice, e o guarda que o remove (G38)
/// continuaria verde.
/// </summary>
public static class HttpToolFunctionNameCollisions
{
    public const string IndexName = "IX_agent_http_tool_operations_agent_function_name";

    /// <summary>
    /// Se a exceção é a violação do índice único do vínculo. O <c>SaveChanges</c> embrulha a
    /// <see cref="PostgresException"/> num <c>DbUpdateException</c>; o <c>ExecuteUpdate</c> a lança direto. Por isso
    /// a cadeia inteira.
    /// </summary>
    public static bool IsViolation(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres)
            {
                return postgres.ConstraintName == IndexName;
            }
        }

        return false;
    }

    /// <summary>
    /// Os nomes repetidos entre Ferramentas diferentes, comparados de forma ordinal (sensível a caixa, a comparação
    /// do <c>ToolNameDeduplicator</c>). Duas operações da mesma Ferramenta com o mesmo nome não contam: o índice da
    /// operação já as impede. Ordem: nome ordinal; dentro dele, Ferramentas por nome e id.
    /// </summary>
    public static IReadOnlyList<HttpToolFunctionNameCollision> Find(IEnumerable<HttpToolFunctionEntry> entries) =>
        entries
            .GroupBy(entry => entry.FunctionName, StringComparer.Ordinal)
            .Select(group => new HttpToolFunctionNameCollision(
                group.Key,
                group
                    .Select(entry => (Id: entry.HttpToolId, Name: entry.HttpToolName))
                    .Distinct()
                    .OrderBy(tool => tool.Name, StringComparer.Ordinal)
                    .ThenBy(tool => tool.Id)
                    .ToList()))
            .Where(collision => collision.HttpTools.Count > 1)
            .OrderBy(collision => collision.FunctionName, StringComparer.Ordinal)
            .ToList();

    public static string BindingMessage(HttpToolFunctionNameCollision collision) =>
        $"A função {collision.FunctionName} aparece em mais de uma Ferramenta deste conjunto: " +
        string.Join(", ", collision.HttpTools.Select(tool => $"{tool.Name} ({tool.Id})")) +
        ". Um agente não pode receber duas funções com o mesmo nome.";

    /// <summary>Os agentes chegam já ordenados por nome e id, pela consulta.</summary>
    public static string RenameMessage(string functionName, IReadOnlyList<HttpToolRenameCollision> agents) =>
        $"O nome {functionName} já é de uma função de outra Ferramenta em agentes que usam esta operação: " +
        string.Join(", ", agents.Select(agent => $"{agent.AgentName} ({agent.HttpToolName})")) +
        ".";
}
