using Buteco.Api.McpServers.OAuth;

namespace Buteco.Api.Tests;

/// <summary>
/// O <c>resource</c> canônico da URL do servidor MCP e a substituição do access token (change
/// mcp-autenticacao-oauth-client-credentials, D3 e D10; tarefas 4.1 e 4.2).
/// </summary>
public class McpOAuthResourceAndRedactionTests
{
    [Theory]
    [InlineData("HTTPS://MCP.Example.com:8443/mcp?api_key=x", "https://mcp.example.com:8443/mcp")]
    [InlineData("https://mcp.example.com:443/mcp", "https://mcp.example.com/mcp")]
    [InlineData("https://mcp.example.com/Caminho/MCP#fragmento", "https://mcp.example.com/Caminho/MCP")]
    [InlineData("http://127.0.0.1:8080/mcp", "http://127.0.0.1:8080/mcp")]
    public void Resource_IsSchemeHostPortAndPath_WithoutQueryAndFragment(string url, string expected) =>
        Assert.Equal(expected, McpOAuthResource.From(url));

    [Fact]
    public void Redaction_ReplacesEveryOccurrenceOfTheToken()
    {
        Assert.Equal("a [redigido] b [redigido]", McpOAuthRedaction.Redact("a tok-1 b tok-1", "tok-1"));
        Assert.Equal("sem token", McpOAuthRedaction.Redact("sem token", "tok-1"));
        Assert.Equal("texto", McpOAuthRedaction.Redact("texto", null));
        Assert.Null(McpOAuthRedaction.Redact(null, "tok-1"));
    }
}
