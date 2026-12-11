using System.Text.Json;
using System.Text.Json.Nodes;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Requests;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.Identity.Validation;
using Buteco.Api.Infrastructure;
using Buteco.HttpToolContract;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.HttpTools.Testing;

/// <summary>
/// As rotas do "Testar" da operação (change testar-operacao, D1, D6 e D13), Admin e Operador. O corpo é lido como JSON
/// cru para recusar, nomeando-o, qualquer campo além dos três aceitos: o destino é sempre o da Ferramenta salva, e o
/// pedido de teste não tem como mudá-lo.
/// </summary>
public static class HttpToolOperationTestEndpoints
{
    public const string OperationField = "operation";
    public const string ArgumentsField = "arguments";
    public const string ConfirmField = "confirmSideEffects";

    public const string UnknownFieldMessage =
        "Campo não aceito no teste. O destino é sempre o da Ferramenta salva; o teste recebe só operation, arguments e confirmSideEffects.";
    public const string NotAnObjectMessage = "O pedido de teste precisa ser um objeto JSON.";
    public const string OperationMissingMessage = "O rascunho da operação é obrigatório.";
    public const string ArgumentsNotAnObjectMessage = "Os argumentos precisam ser um objeto JSON, como o modelo os mandaria.";
    public const string ConfirmNotABooleanMessage = "A confirmação precisa ser verdadeiro ou falso.";
    public const string ConfirmRequiredMessage =
        "Esta chamada cria ou altera dados na API. Confirme com confirmSideEffects verdadeiro para testar.";

    private static readonly string[] Accepted = [OperationField, ArgumentsField, ConfirmField];

    // O rascunho também recusa campo desconhecido: nem dentro de operation há como pedir outro destino.
    private static readonly JsonSerializerOptions OperationJson = new(JsonSerializerOptions.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };
    public const string OperationUnreadableMessage =
        "O rascunho da operação não pôde ser lido: há campo não aceito (o destino é sempre o da Ferramenta salva) ou de tipo errado.";
    private static readonly string[] SideEffectMethods = ["POST", "PUT", "PATCH"];

    public static IEndpointRouteBuilder MapHttpToolOperationTestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/http-tools/{id:guid}/operations");
        group.MapPost("/test", TestDraftAsync);
        group.MapPost("/{operationId:guid}/test", TestSavedAsync);
        return app;
    }

    private static Task<IResult> TestDraftAsync(Guid id, JsonElement body, HttpContext httpContext, AppDbContext dbContext, HttpToolOperationTester tester, CancellationToken cancellationToken) =>
        TestAsync(id, operationId: null, body, httpContext, dbContext, tester, cancellationToken);

    private static Task<IResult> TestSavedAsync(Guid id, Guid operationId, JsonElement body, HttpContext httpContext, AppDbContext dbContext, HttpToolOperationTester tester, CancellationToken cancellationToken) =>
        TestAsync(id, operationId, body, httpContext, dbContext, tester, cancellationToken);

    private static async Task<IResult> TestAsync(
        Guid id,
        Guid? operationId,
        JsonElement body,
        HttpContext httpContext,
        AppDbContext dbContext,
        HttpToolOperationTester tester,
        CancellationToken cancellationToken)
    {
        if (ReadRequest(body, out var request, out var arguments, out var confirm) is { } malformed)
        {
            return TypedResults.ValidationProblem(malformed);
        }

        var tool = await dbContext.HttpTools.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (tool is null)
        {
            return TypedResults.NotFound();
        }

        IReadOnlyList<HttpToolOperationParameter>? savedParameters = null;
        if (operationId is { } savedId)
        {
            var saved = await dbContext.HttpToolOperations.AsNoTracking().FirstOrDefaultAsync(
                operation => operation.Id == savedId && operation.HttpToolId == id,
                cancellationToken);
            if (saved is null)
            {
                return TypedResults.NotFound();
            }

            savedParameters = saved.Parameters;
        }

        // As regras do cadastro da operação (#343), contra a Ferramenta salva. Sobre uma operação salva, o segredo não
        // reenviado vale o gravado, como na edição.
        var errors = new Dictionary<string, string[]>();
        var draft = HttpToolOperationRules.Validate(request!, tool, allowSecretWithoutValue: operationId is not null, errors);
        if (draft is null)
        {
            return TypedResults.ValidationProblem(errors.ToDictionary(error => $"{OperationField}.{error.Key}", error => error.Value));
        }

        // A confirmação antes de qualquer decifra ou requisição (D6).
        if (SideEffectMethods.Contains(draft.Method, StringComparer.Ordinal) && confirm != true)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [ConfirmField] = [ConfirmRequiredMessage] });
        }

        Guid? userId = Guid.TryParse(httpContext.User.FindFirst(IssuerTokenAuthentication.SubjectClaim)?.Value, out var parsed) ? parsed : null;
        return TypedResults.Ok(await tester.TestAsync(tool, draft, savedParameters, arguments!, userId, cancellationToken));
    }

    private static Dictionary<string, string[]>? ReadRequest(JsonElement body, out HttpToolOperationRequest? request, out JsonObject? arguments, out bool? confirm)
    {
        request = null;
        arguments = new JsonObject();
        confirm = null;
        if (body.ValueKind != JsonValueKind.Object)
        {
            return new() { [string.Empty] = [NotAnObjectMessage] };
        }

        var errors = new Dictionary<string, string[]>();
        JsonElement? operation = null;
        foreach (var property in body.EnumerateObject())
        {
            switch (Accepted.FirstOrDefault(name => string.Equals(name, property.Name, StringComparison.OrdinalIgnoreCase)))
            {
                case OperationField:
                    operation = property.Value;
                    break;
                case ArgumentsField:
                    if (property.Value.ValueKind == JsonValueKind.Null)
                    {
                        break;
                    }

                    arguments = property.Value.ValueKind == JsonValueKind.Object
                        ? HttpToolArguments.ToJsonObject(property.Value.EnumerateObject().Select(member => new KeyValuePair<string, object?>(member.Name, member.Value)))
                        : null;
                    if (arguments is null)
                    {
                        errors[ArgumentsField] = [ArgumentsNotAnObjectMessage];
                    }

                    break;
                case ConfirmField:
                    if (property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        confirm = property.Value.GetBoolean();
                    }
                    else if (property.Value.ValueKind != JsonValueKind.Null)
                    {
                        errors[ConfirmField] = [ConfirmNotABooleanMessage];
                    }

                    break;
                default:
                    errors[property.Name] = [UnknownFieldMessage];
                    break;
            }
        }

        if (operation is not { ValueKind: JsonValueKind.Object } operationObject)
        {
            errors[OperationField] = [OperationMissingMessage];
        }
        else
        {
            try
            {
                request = operationObject.Deserialize<HttpToolOperationRequest>(OperationJson);
            }
            catch (JsonException)
            {
                errors[OperationField] = [OperationUnreadableMessage];
            }
        }

        return errors.Count > 0 ? errors : null;
    }
}
