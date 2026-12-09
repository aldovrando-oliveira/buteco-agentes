using System.Text.Json;
using Buteco.HttpToolContract;
using Buteco.Workers.HttpTools.Entities;
using Buteco.Workers.OutboundAuth;
using Microsoft.Extensions.AI;

namespace Buteco.Workers.HttpTools;

/// <summary>
/// Tudo que uma chamada precisa, preparado na resolução (change execucao-de-ferramentas, D3 e D7). Guarda a
/// credencial e os valores secretos decifrados até o fim da execução, em memória; nenhum <c>ToString</c> os
/// expõe (o <c>record</c> é <c>class</c> com o <c>PrintMembers</c> sobrescrito).
/// </summary>
public sealed record HttpToolCall(
    Guid AgentId,
    Guid HttpToolId,
    string HttpToolName,
    HttpToolAuthType AuthType,
    HttpToolFunctionDefinition Definition,
    HttpToolInvocationShape Request,
    IReadOnlyList<HttpToolParameterShape> Parameters,
    int TimeoutSeconds,
    int ResponseMaxCharacters,
    string? Credential,
    OAuthTarget? OAuthTarget)
{
    /// <summary>Os segredos da chamada para a omissão no texto (D12): a credencial e os valores fixos secretos.</summary>
    public IEnumerable<string> Secrets =>
        (Credential is { Length: > 0 } credential ? [credential] : Array.Empty<string>()).Concat(Request.SecretValues);

    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("HttpToolId = ").Append(HttpToolId).Append(", FunctionName = ").Append(Definition.Name);
        return true;
    }
}

/// <summary>
/// Uma operação vinculada como <see cref="AIFunction"/> (change execucao-de-ferramentas, D4). Nome, descrição e
/// <see cref="JsonSchema"/> são os da projeção da lib, a mesma da prévia "O que o agente vê": a definição que
/// vai ao provedor é, campo a campo, <c>HttpToolFunctionProjection.Project(...).ToJson()</c> (R7). A invocação
/// não lança por falha da chamada: toda falha vira um texto fixo da lib (D11); só a parada do processo propaga.
/// </summary>
public sealed class HttpToolFunction(HttpToolInvoker invoker, HttpToolCall call) : AIFunction
{
    private readonly JsonElement _schema = JsonSerializer.SerializeToElement(call.Definition.Parameters);

    public override string Name => call.Definition.Name;

    public override string Description => call.Definition.Description;

    public override JsonElement JsonSchema => _schema;

    /// <summary>A Ferramenta da função, para o teste e o log; nunca o id da operação (D14).</summary>
    public Guid HttpToolId => call.HttpToolId;

    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken) =>
        await invoker.InvokeAsync(call, arguments, cancellationToken);
}
