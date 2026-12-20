using Buteco.Api.Identity.Clients;
using Buteco.Api.Knowledge.Indexing;
using Buteco.Api.Tests.Knowledge;
using Buteco.Api.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests;

/// <summary>
/// O que a <see cref="EmittedSqlCapture"/> conta (change intermitentes-do-api, #388, #232, design D3): só os comandos da
/// ação medida. A <c>SummaryQuery_CostDoesNotGrowWithNumberOfBases</c> reprovava às vezes porque o aquecimento do emissor,
/// um serviço hospedado do mesmo host, emitia o catálogo de clientes e o bootstrap dentro da janela.
/// </summary>
public class EmittedSqlCaptureTests(ApiFactoryFixture fixture) : IClassFixture<ApiFactoryFixture>
{
    private const string SummaryRoute = "/knowledge-bases/indexing-summary";

    /// <summary>
    /// <b>O guarda.</b> O catálogo real roda dentro da janela num fluxo sem a marca da captura e sem
    /// <c>HttpContext</c>, como o de um serviço hospedado, e a ação espera ele terminar: o comando de fundo está na
    /// janela sempre, sem depender de tempo. A captura do host inteiro conta os comandos do catálogo e reprova.
    /// </summary>
    [Fact]
    public async Task BackgroundCommandInsideTheWindow_IsNotCounted()
    {
        var client = fixture.CreateClient();
        var knowledgeBase = await client.CreateBaseAsync("Base captura de fundo");
        await client.CreateDocumentAsync(knowledgeBase.Id, "Documento captura de fundo");

        var commands = await fixture.SqlCapture.CaptureAsync(async () =>
        {
            await RunAsBackgroundServiceAsync(async services =>
                await services.GetRequiredService<IIdentityClientCatalog>().SyncAsync(CancellationToken.None));

            (await client.GetAsync(SummaryRoute)).EnsureSuccessStatusCode();
        });

        var rendered = string.Join("\n---\n", commands);
        Assert.DoesNotContain(commands, command => command.Contains("openiddict", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command.Contains("pg_advisory_xact_lock", StringComparison.Ordinal));
        Assert.True(commands.Count == 2, $"Esperados os 2 comandos da requisição, capturados {commands.Count}:\n{rendered}");
    }

    /// <summary>
    /// <b>O par.</b> Uma chamada direta a serviço, no fluxo da própria ação e sem requisição, continua contada: é o
    /// que medem as capturas da limpeza de tokens e da varredura de indexação.
    /// </summary>
    [Fact]
    public async Task DirectCallInsideTheWindow_IsCounted()
    {
        var commands = await fixture.SqlCapture.CaptureAsync(async () =>
            await fixture.Services.GetRequiredService<KnowledgeIndexingRequestDispatcher>().SweepOnceAsync(CancellationToken.None));

        Assert.Contains(commands, command => command.Contains("FOR UPDATE SKIP LOCKED", StringComparison.Ordinal));
    }

    /// <summary>
    /// Roda <paramref name="work"/> num escopo do host, num fluxo de execução que não herda o da ação: sem a marca da
    /// captura e sem <c>HttpContext</c>, como um serviço hospedado iniciado na subida do host.
    /// </summary>
    private async Task RunAsBackgroundServiceAsync(Func<IServiceProvider, Task> work)
    {
        Task background;
        using (ExecutionContext.SuppressFlow())
        {
            background = Task.Run(async () =>
            {
                await using var scope = fixture.Services.CreateAsyncScope();
                await work(scope.ServiceProvider);
            });
        }

        await background;
    }
}
