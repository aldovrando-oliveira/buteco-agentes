using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Requests;
using Buteco.Api.HttpTools.Validation;
using Buteco.Api.OutboundAuth;
using Buteco.HttpToolContract;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// O cadastro da operação e a execução reservam os mesmos nomes de header de parâmetro (change
/// execucao-de-ferramentas, D6; cenário "O cadastro e a execução reservam os mesmos nomes" de
/// http-tool-operation-catalog). A execução recusa o nome reservado pela lista da lib e o que o .NET não
/// aceita como header de requisição; o cadastro recusa pela forma e pela mesma lista.
/// </summary>
public class HttpToolHeaderAgreementTests
{
    private static readonly HttpTool CustomHeaderTool = new("Pedidos", "", "https://api.test/v1", OutboundAuthType.CustomHeader, "cifrado", "X-Api-Key", null, 15, 8000);

    public static TheoryData<string> Names()
    {
        var names = new TheoryData<string>();
        foreach (var name in HttpToolHeaderRules.ReservedParameterHeaderNames
            .Concat(OutboundAuthHeaderRules.ReservedNames)
            .Concat(["x-api-key", "X-Api-Key", "X-Cliente", "Mcp-Session-Id", "Content-Type", "Content-Length", "X-Versao"])
            .Distinct(StringComparer.Ordinal))
        {
            names.Add(name);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void RegistrationRefuses_ExactlyWhatTheExecutionRefuses(string name)
    {
        var errors = new Dictionary<string, string[]>();
        var request = new HttpToolOperationRequest("GET", "/pedidos", "buscar_pedidos", "Busca pedidos.", false, null, null,
            [new HttpToolOperationParameterRequest(name, "Header", "String", "Model", null, null, null, null)], null);

        HttpToolOperationRules.Validate(request, CustomHeaderTool, false, errors);
        var registrationRefuses = errors.ContainsKey("parameters[0].name");
        var executionRefuses = HttpToolHeaderRules.IsReservedParameterHeader(name, CustomHeaderTool.AuthHeaderName) ||
            !HttpToolHeaderRules.IsAcceptedRequestHeaderName(name);

        Assert.Equal(executionRefuses, registrationRefuses);
    }

    [Fact]
    public void CredentialReservedNames_AreInTheParameterList() =>
        Assert.All(OutboundAuthHeaderRules.ReservedNames, name =>
            Assert.Contains(name, HttpToolHeaderRules.ReservedParameterHeaderNames, StringComparer.OrdinalIgnoreCase));
}
