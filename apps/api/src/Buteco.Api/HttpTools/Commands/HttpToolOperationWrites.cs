using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Responses;
using Buteco.Api.HttpTools.Validation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Buteco.Api.HttpTools.Commands;

public enum HttpToolOperationWriteOutcome
{
    Written,
    NotFound,
    Conflict,
    SecretMissing,

    // O renomeio colidiria, em algum agente que tem a operação vinculada, com a função de outra Ferramenta
    // (change vinculo-agente-operacao, D5 e D9). 400 em functionName.
    FunctionNameCollision,
}

/// <summary>O resultado neutro do cadastro e da edição da operação, sem tipos de <c>HttpResults</c>.</summary>
/// <param name="Field">Com <see cref="HttpToolOperationWriteOutcome.SecretMissing"/>: a chave do erro (<c>parameters[i].fixedValue</c>).</param>
/// <param name="CollisionMessage">Com <see cref="HttpToolOperationWriteOutcome.FunctionNameCollision"/>: a mensagem com os agentes afetados.</param>
public sealed record HttpToolOperationWriteResult(
    HttpToolOperationWriteOutcome Outcome,
    HttpToolOperationResponse? Operation = null,
    string? ConflictTitle = null,
    string? Field = null,
    string? CollisionMessage = null)
{
    public static HttpToolOperationWriteResult Written(HttpToolOperationResponse operation) => new(HttpToolOperationWriteOutcome.Written, operation);

    public static HttpToolOperationWriteResult Conflict(string title) => new(HttpToolOperationWriteOutcome.Conflict, ConflictTitle: title);

    public static HttpToolOperationWriteResult FunctionNameCollision(string message) =>
        new(HttpToolOperationWriteOutcome.FunctionNameCollision, CollisionMessage: message);
}

/// <summary>O que o cadastro e a edição dividem: os campos validados e o 409 pelo nome do índice (D1).</summary>
public static class HttpToolOperationWrites
{
    public const string MethodPathIndexName = "IX_http_tool_operations_tool_method_path";
    public const string FunctionNameIndexName = "IX_http_tool_operations_tool_function_name";

    public const string MethodPathInUseMessage = "Esta Ferramenta já tem uma operação com o mesmo verbo e o mesmo path.";
    public const string FunctionNameInUseMessage = "Esta Ferramenta já tem uma função com este nome.";

    public static HttpToolOperationDetails Details(HttpToolOperationDraft draft, IReadOnlyList<HttpToolOperationParameter> parameters) => new(
        draft.Method,
        draft.PathTemplate,
        draft.FunctionName,
        draft.FunctionDescription,
        draft.AskConfirmation,
        draft.TimeoutSeconds,
        draft.ResponseMaxCharacters,
        parameters,
        draft.BodyText);

    public static string? ConflictTitle(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres
            ? postgres.ConstraintName switch
            {
                MethodPathIndexName => MethodPathInUseMessage,
                FunctionNameIndexName => FunctionNameInUseMessage,
                _ => null,
            }
            : null;
}
