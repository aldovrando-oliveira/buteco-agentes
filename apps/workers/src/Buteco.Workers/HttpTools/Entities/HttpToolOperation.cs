using Buteco.HttpToolContract;

namespace Buteco.Workers.HttpTools.Entities;

/// <summary>
/// Espelho somente-leitura de <c>http_tool_operations</c>, gravada pelo apps/api (#343; change
/// execucao-de-ferramentas, D1). <see cref="Parameters"/> e <see cref="BodySchema"/> são lidos como
/// TEXTO e só desserializados na resolução: um <c>jsonb</c> estranho tira aquela função (D5), e não
/// derruba a consulta inteira. O <c>BodySchema</c> como texto também preserva a ordem das chaves, que é a
/// ordem que o modelo recebe.
/// </summary>
public class HttpToolOperation
{
    public Guid Id { get; private set; }

    public Guid HttpToolId { get; private set; }

    public string Method { get; private set; } = null!;

    public string PathTemplate { get; private set; } = null!;

    public string FunctionName { get; private set; } = null!;

    public string FunctionDescription { get; private set; } = null!;

    public bool AskConfirmation { get; private set; }

    public int? TimeoutSeconds { get; private set; }

    public int? ResponseMaxCharacters { get; private set; }

    // O jsonb como texto (PascalCase, enums pelo nome).
    public string Parameters { get; private set; } = "[]";

    // O json como texto, ou nulo sem body.
    public string? BodySchema { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private HttpToolOperation()
    {
    }
}

/// <summary>
/// Um parâmetro como o apps/api o grava no <c>jsonb</c> (o <c>HttpToolOperationParameter</c> de lá): os
/// enums da lib pelo nome, <c>FixedValue</c> só no fixo não secreto, <c>EncryptedFixedValue</c> só no
/// secreto.
/// </summary>
public sealed record HttpToolOperationParameterRow(
    string Name,
    HttpToolParameterLocation Location,
    HttpToolParameterType Type,
    HttpToolParameterSource Source,
    bool Required,
    string? Description,
    string? FixedValue,
    bool Secret,
    string? EncryptedFixedValue);
