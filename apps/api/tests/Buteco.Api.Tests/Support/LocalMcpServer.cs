using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Um servidor MCP mínimo, de verdade, em <c>127.0.0.1</c> com porta livre: os testes da
/// política de destino precisam de socket real, porque a guarda age no <c>ConnectCallback</c>
/// (change mcp-destino-das-requisicoes, D2). Responde ao handshake como o
/// <see cref="FakeMcpServerHttpMessageHandler"/>, ou com o status de <see cref="RespondWithStatus"/>.
/// </summary>
public sealed class LocalMcpServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private int _requestCount;

    private LocalMcpServer(WebApplication app) => _app = app;

    public string BaseUrl { get; private set; } = string.Empty;

    public int RequestCount => Volatile.Read(ref _requestCount);

    /// <summary>Quando definido, toda requisição recebe este status, com <c>Location</c> se houver.</summary>
    public (int Status, string? Location)? RespondWithStatus { get; set; }

    public static async Task<LocalMcpServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var server = new LocalMcpServer(app);

        app.Run(context => server.HandleAsync(context));
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        server.BaseUrl = address;
        return server;
    }

    private async Task HandleAsync(HttpContext context)
    {
        Interlocked.Increment(ref _requestCount);

        if (RespondWithStatus is { } forced)
        {
            context.Response.StatusCode = forced.Status;
            if (forced.Location is not null)
            {
                context.Response.Headers.Location = forced.Location;
            }

            return;
        }

        if (!HttpMethods.IsPost(context.Request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return;
        }

        using var document = await JsonDocument.ParseAsync(context.Request.Body);
        var root = document.RootElement;
        var method = root.TryGetProperty("method", out var methodProperty) ? methodProperty.GetString() : null;
        if (method is null || !root.TryGetProperty("id", out var idProperty))
        {
            context.Response.StatusCode = StatusCodes.Status202Accepted;
            return;
        }

        var id = idProperty.GetRawText();
        var json = method switch
        {
            "server/discover" => "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"error\":{\"code\":-32601,\"message\":\"Method not found\"}}",
            "initialize" => "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"result\":{\"protocolVersion\":\"2025-11-25\",\"capabilities\":{\"tools\":{}},\"serverInfo\":{\"name\":\"local-mcp\",\"version\":\"1.0.0\"}}}",
            "tools/list" => "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"result\":{\"tools\":[]}}",
            _ => "{\"jsonrpc\":\"2.0\",\"id\":" + id + ",\"result\":{}}",
        };
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(json);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
