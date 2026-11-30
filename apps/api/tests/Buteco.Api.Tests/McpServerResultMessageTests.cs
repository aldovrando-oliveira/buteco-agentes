using System.Net;
using System.Net.Http.Json;
using Buteco.Api.AgentMcpBindings.Requests;
using Buteco.Api.Agents.Requests;
using Buteco.Api.Agents.Responses;
using Buteco.Api.McpServers.Connectivity;
using Buteco.Api.McpServers.Requests;
using Buteco.Api.McpServers.Responses;
using Buteco.Api.Tests.Support;
using Microsoft.AspNetCore.Mvc;

namespace Buteco.Api.Tests;

/// <summary>
/// O resultado do teste, da descoberta e do vínculo traz o motivo e um texto fixo, sem
/// conteúdo da resposta do servidor (change mcp-destino-das-requisicoes, D7, D8 e D9). O
/// servidor falso devolve uma sentinela no corpo; nenhum resultado pode contê-la.
/// </summary>
public class McpServerResultMessageTests(McpConnectionTestFixture factory) : IClassFixture<McpConnectionTestFixture>
{
    private const string Sentinel = "SENTINELA-CORPO-DO-SERVIDOR-320";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ErrorStatusWithBody_ReturnsUnexpectedResponse_WithTheStatusOnly()
    {
        Reset();
        factory.McpServerHandler.RespondWith = () => Response(HttpStatusCode.InternalServerError);

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.UnexpectedResponse, result.FailureReason);
        Assert.Equal("O servidor MCP respondeu com HTTP 500.", result.Message);
    }

    [Fact]
    public async Task JsonRpcErrorInTheHandshake_ReturnsUnexpectedResponse_WithoutTheServerMessage()
    {
        Reset();
        factory.McpServerHandler.InitializeJsonRpcErrorMessage = Sentinel;

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.UnexpectedResponse, result.FailureReason);
        Assert.Equal("O servidor MCP recusou o handshake do protocolo.", result.Message);
    }

    // Toda resposta de 300 a 399, com ou sem Location, inclusive o 304 (D7, V15).
    [Theory]
    [InlineData(300, true)]
    [InlineData(301, true)]
    [InlineData(302, true)]
    [InlineData(303, true)]
    [InlineData(304, false)]
    [InlineData(305, true)]
    [InlineData(306, false)]
    [InlineData(307, true)]
    [InlineData(307, false)]
    [InlineData(308, true)]
    [InlineData(399, true)]
    public async Task AnyStatusFrom300To399_ReturnsRedirectRefused_WithTheStatus(int status, bool withLocation)
    {
        Reset();
        factory.McpServerHandler.RespondWith = () =>
        {
            var response = Response((HttpStatusCode)status);
            if (withLocation)
            {
                response.Headers.Location = new Uri("https://outro.exemplo.com/final");
            }

            return response;
        };

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.RedirectRefused, result.FailureReason);
        Assert.Equal($"O servidor MCP respondeu com HTTP {status}, um redirecionamento, que não é seguido. Cadastre a URL final do servidor.", result.Message);
    }

    [Fact]
    public async Task SavedCustomHeaderServer_Answering308_IsRedirectRefused_AndNothingGoesToTheLocation()
    {
        Reset();
        var created = await _client.PostAsJsonAsync("/mcp-servers",
            new CreateMcpServerRequest("Servidor 308", "", "https://mcp.exemplo.com/mcp", "CustomHeader", "token-do-308", "X-API-TOKEN"));
        created.EnsureSuccessStatusCode();
        var server = (await created.Content.ReadFromJsonAsync<McpServerResponse>())!;
        factory.McpServerHandler.RespondWith = () =>
        {
            var response = Response(HttpStatusCode.PermanentRedirect);
            response.Headers.Location = new Uri("https://outro.exemplo.com/mcp");
            return response;
        };

        var response = await _client.PostAsync($"/mcp-servers/{server.Id}/test", null);

        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
        Assert.Equal(McpConnectionTestFailureReason.RedirectRefused, result.FailureReason);
        Assert.DoesNotContain(factory.McpServerHandler.RequestedUris, uri => uri.Host == "outro.exemplo.com");
    }

    [Fact]
    public async Task Discovery_ErrorStatusWithBody_DoesNotReturnTheBody()
    {
        Reset();
        var server = await CreateNoneServerAsync("Servidor 500 tools");
        factory.McpServerHandler.RespondWith = () => Response(HttpStatusCode.InternalServerError);

        var response = await _client.GetAsync($"/mcp-servers/{server.Id}/tools");

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Sentinel, body);
        var result = (await response.Content.ReadFromJsonAsync<McpServerToolsResponse>())!;
        Assert.Equal(McpConnectionTestFailureReason.UnexpectedResponse, result.FailureReason);
        Assert.Equal("O servidor MCP respondeu com HTTP 500.", result.Message);
    }

    [Fact]
    public async Task AgentBinding_502Detail_DoesNotCarryTheBody()
    {
        Reset();
        var agentResponse = await _client.PostAsJsonAsync("/agents", new CreateAgentRequest("Agente Sentinela", "Instruções.", "openai", "gpt-5.6-sol"));
        agentResponse.EnsureSuccessStatusCode();
        var agent = (await agentResponse.Content.ReadFromJsonAsync<AgentResponse>())!;
        var server = await CreateNoneServerAsync("Servidor Sentinela Vínculo");
        factory.McpServerHandler.RespondWith = () => Response(HttpStatusCode.InternalServerError);

        var response = await _client.PutAsJsonAsync($"/agents/{agent.Id}/mcp-servers",
            new ReplaceAgentMcpServersRequest([new AgentMcpServerBindingRequest(server.Id, ["read_file"])]));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Sentinel, body);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("O servidor MCP respondeu com HTTP 500.", problem.Detail);
    }

    // Erro JSON-RPC no tools/list, com o handshake aceito (decisão do dono, 30/11/2026): na
    // descoberta e no 502 do vínculo, o texto diz que a listagem foi recusada, e não o
    // handshake.
    [Fact]
    public async Task Discovery_JsonRpcErrorAfterTheHandshake_SaysTheToolsListingWasRefused()
    {
        Reset();
        factory.McpServerHandler.ToolsListJsonRpcErrorMessage = Sentinel;
        var server = await CreateNoneServerAsync("Servidor tools/list recusado");

        var response = await _client.GetAsync($"/mcp-servers/{server.Id}/tools");

        Assert.DoesNotContain(Sentinel, await response.Content.ReadAsStringAsync());
        var result = (await response.Content.ReadFromJsonAsync<McpServerToolsResponse>())!;
        Assert.Equal(McpConnectionTestFailureReason.UnexpectedResponse, result.FailureReason);
        Assert.Equal("O servidor MCP aceitou a conexão, mas recusou a listagem de tools.", result.Message);
    }

    [Fact]
    public async Task AgentBinding_JsonRpcErrorAfterTheHandshake_502DetailSaysTheToolsListingWasRefused()
    {
        Reset();
        factory.McpServerHandler.ToolsListJsonRpcErrorMessage = Sentinel;
        var agentResponse = await _client.PostAsJsonAsync("/agents", new CreateAgentRequest("Agente tools/list recusado", "Instruções.", "openai", "gpt-5.6-sol"));
        agentResponse.EnsureSuccessStatusCode();
        var agent = (await agentResponse.Content.ReadFromJsonAsync<AgentResponse>())!;
        var server = await CreateNoneServerAsync("Servidor tools/list recusado no vínculo");

        var response = await _client.PutAsJsonAsync($"/agents/{agent.Id}/mcp-servers",
            new ReplaceAgentMcpServersRequest([new AgentMcpServerBindingRequest(server.Id, ["read_file"])]));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.DoesNotContain(Sentinel, await response.Content.ReadAsStringAsync());
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("O servidor MCP aceitou a conexão, mas recusou a listagem de tools.", problem.Detail);
    }

    [Fact]
    public async Task Discovery_JsonRpcErrorInTheHandshake_KeepsTheHandshakeText()
    {
        Reset();
        var server = await CreateNoneServerAsync("Servidor handshake recusado na descoberta");
        factory.McpServerHandler.InitializeJsonRpcErrorMessage = Sentinel;

        var response = await _client.GetAsync($"/mcp-servers/{server.Id}/tools");

        var result = (await response.Content.ReadFromJsonAsync<McpServerToolsResponse>())!;
        Assert.Equal(McpConnectionTestFailureReason.UnexpectedResponse, result.FailureReason);
        Assert.Equal("O servidor MCP recusou o handshake do protocolo.", result.Message);
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, "O nome do servidor não foi encontrado (DNS).")]
    [InlineData(HttpRequestError.ConnectionError, "A conexão com o servidor não foi estabelecida.")]
    [InlineData(HttpRequestError.SecureConnectionError, "A conexão segura (TLS) com o servidor falhou.")]
    [InlineData(HttpRequestError.Unknown, "Não foi possível conectar ao servidor MCP.")]
    public async Task NetworkFailure_ReturnsHostUnreachable_WithTheFixedCategoryText(HttpRequestError error, string expected)
    {
        Reset();
        factory.McpServerHandler.ThrowOnSend = new HttpRequestException(error, $"{Sentinel} mensagem da exceção");

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.HostUnreachable, result.FailureReason);
        Assert.Equal(expected, result.Message);
    }

    [Fact]
    public async Task UnexpectedException_ReturnsUnknown_WithoutTheExceptionMessage()
    {
        Reset();
        factory.McpServerHandler.ThrowOnSend = new InvalidOperationException($"{Sentinel} falha qualquer");

        var result = await TestUnsavedAsync();

        Assert.Equal(McpConnectionTestFailureReason.Unknown, result.FailureReason);
        Assert.Equal("Falha inesperada ao testar o servidor MCP.", result.Message);
    }

    private async Task<McpConnectionTestResult> TestUnsavedAsync()
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers/test", new TestMcpServerConfigRequest("https://mcp.exemplo.com/mcp", "None", null));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Sentinel, body);
        var result = (await response.Content.ReadFromJsonAsync<McpConnectionTestResult>())!;
        Assert.False(result.Success);
        return result;
    }

    private async Task<McpServerResponse> CreateNoneServerAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/mcp-servers", new CreateMcpServerRequest(name, "", "https://mcp.exemplo.com/mcp", "None", null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<McpServerResponse>())!;
    }

    private static HttpResponseMessage Response(HttpStatusCode status) => new(status)
    {
        Content = new StringContent(Sentinel),
    };

    private void Reset()
    {
        factory.McpServerHandler.SimulateUnreachable = false;
        factory.McpServerHandler.RequiredBearerToken = null;
        factory.McpServerHandler.RequiredHeader = null;
        factory.McpServerHandler.RespondWith = null;
        factory.McpServerHandler.InitializeJsonRpcErrorMessage = null;
        factory.McpServerHandler.ThrowOnSend = null;
        factory.McpServerHandler.ToolsListJsonRpcErrorMessage = null;
        factory.McpServerHandler.AvailableTools = [];
    }
}
