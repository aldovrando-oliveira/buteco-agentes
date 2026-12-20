using Buteco.Connectors.Auth;
using Buteco.Connectors.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Buteco.Connectors.Tests;

/// <summary>
/// Unidade do <see cref="IssuerKeysRetriever"/> (design.md da change
/// validacao-jwks-inbox-connectors, D3 e D4), com o relógio na mão
/// (<see cref="ManualTimeProvider"/>). Mesmos casos do <c>apps/inbox</c>.
/// </summary>
public class IssuerKeysRetrieverTests
{
    private readonly TestIssuer _issuer = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
    private readonly IssuerKeysState _state = new();
    private readonly CapturingLoggerProvider _logs = new();

    [Fact]
    public async Task Success_ReturnsTheConfiguredIssuerAndThePublishedKeys_AndMarksObtained()
    {
        var configuration = await GetAsync(CreateRetriever());

        Assert.Equal(TestIssuer.Issuer, configuration.Issuer);
        Assert.Equal(_issuer.SigningKey.KeyId, Assert.Single(configuration.SigningKeys).KeyId);
        Assert.True(_state.Obtained);
        Assert.Contains(_logs.Lines, line => line.StartsWith("Information", StringComparison.Ordinal) && line.Contains(_issuer.SigningKey.KeyId, StringComparison.Ordinal));
    }

    [Fact]
    public async Task DivergentIssuer_Fails_LogsBothValues_AndStaysNotObtained()
    {
        _issuer.AnnouncedIssuer = "https://outro.exemplo.test/";

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => GetAsync(CreateRetriever()));

        Assert.Contains("https://outro.exemplo.test/", exception.Message, StringComparison.Ordinal);
        Assert.Contains(TestIssuer.Issuer, exception.Message, StringComparison.Ordinal);
        Assert.Contains(_logs.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(exception.Message, StringComparison.Ordinal));
        Assert.Equal(0, _issuer.JwksRequests);
        Assert.False(_state.Obtained);
    }

    [Fact]
    public async Task EmptyJwks_Fails_AndStaysNotObtained()
    {
        _issuer.Retire(_issuer.SigningKey);

        await Assert.ThrowsAnyAsync<Exception>(() => GetAsync(CreateRetriever()));

        Assert.False(_state.Obtained);
    }

    [Fact]
    public async Task WithinTheBackoffAfterAFailure_FailsWithoutHttp_ThenFetchesAgain()
    {
        var retriever = CreateRetriever();
        _issuer.Availability = IssuerAvailability.Unreachable;
        await Assert.ThrowsAnyAsync<Exception>(() => GetAsync(retriever));
        Assert.Single(_issuer.Requests);
        _issuer.Availability = IssuerAvailability.Online;

        _time.Advance(TimeSpan.FromSeconds(9));
        await Assert.ThrowsAnyAsync<Exception>(() => GetAsync(retriever));
        Assert.Single(_issuer.Requests);

        _time.Advance(TimeSpan.FromSeconds(1));
        await GetAsync(retriever);
        Assert.Equal(3, _issuer.Requests.Count);
        Assert.True(_state.Obtained);
    }

    [Fact]
    public async Task FetchFailure_IsLoggedAsWarning_NamingTheKeyWithoutEchoingTheAddress()
    {
        _issuer.Availability = IssuerAvailability.Unreachable;

        await Assert.ThrowsAnyAsync<Exception>(() => GetAsync(CreateRetriever()));

        var warning = Assert.Single(_logs.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal));
        Assert.Contains("Api:BaseUrl", warning, StringComparison.Ordinal);
        Assert.DoesNotContain(TestIssuer.InternalBaseUrl, warning, StringComparison.Ordinal);
    }

    private static Task<OpenIdConnectConfiguration> GetAsync(IssuerKeysRetriever retriever) =>
        retriever.GetConfigurationAsync("ignorado", new HttpDocumentRetriever(), CancellationToken.None);

    private IssuerKeysRetriever CreateRetriever()
    {
        var services = new ServiceCollection();
        services.AddHttpClient(IssuerKeysRetriever.HttpClientName, client => client.BaseAddress = new Uri(TestIssuer.InternalBaseUrl))
            .ConfigurePrimaryHttpMessageHandler(_issuer.CreateHandler);
        var httpClientFactory = services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();

        return new IssuerKeysRetriever(
            httpClientFactory,
            Microsoft.Extensions.Options.Options.Create(new IssuerTokenOptions { Issuer = TestIssuer.Issuer }),
            _state,
            new IssuerKeysSchedule(),
            _time,
            LoggerFactory.Create(logging => logging.AddProvider(_logs)).CreateLogger<IssuerKeysRetriever>());
    }
}

/// <summary>
/// Unidade do <see cref="IssuerKeysRefreshService"/> (D4): tentativa a cada 10 s até
/// obter, depois o tique de 10 min, e a falha de cada iteração capturada (convenção 4).
///
/// <para>
/// <b>O relógio só avança depois do timer armado</b> (change testes-com-relogio-real, #371,
/// design D3): a mesma corrida do caso gêmeo do inbox. A espera de 50 ms em tempo real que
/// havia aqui só encurtava a janela; com a CPU estrangulada, ela não bastava. O falso segura
/// a volta de cada chamada, para a janela existir sempre, e o teste espera o timer.
/// </para>
/// </summary>
public class IssuerKeysRefreshServiceTests
{
    // A volta de cada chamada ao emissor demora em tempo real: abre, sempre, a janela entre a
    // chamada contada e o timer seguinte armado. Sem a espera do timer, o caso reprova.
    private static readonly TimeSpan CallReturnDelay = TimeSpan.FromMilliseconds(150);

    [Fact]
    public async Task RetriesEveryTenSecondsUntilObtained_ThenTicksEveryTenMinutes_SurvivingFailures()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
        var state = new IssuerKeysState();
        var manager = new ScriptedConfigurationManager(state, failuresBeforeSuccess: 2);
        using var service = new IssuerKeysRefreshService(manager, state, new IssuerKeysSchedule(), time, NullLogger<IssuerKeysRefreshService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await Poll.UntilAsync(() => manager.Calls == 1, "a primeira tentativa não aconteceu no start");

        await AdvanceAndExpectAsync(time, manager, TimeSpan.FromSeconds(9.9), expectedCalls: 1);
        await AdvanceAndExpectAsync(time, manager, TimeSpan.FromSeconds(0.1), expectedCalls: 2);
        await AdvanceAndExpectAsync(time, manager, TimeSpan.FromSeconds(10), expectedCalls: 3);

        // A 3ª chamada é contada ao começar, e a volta dela, a que marca as chaves obtidas, demora.
        await Poll.UntilAsync(() => state.Obtained, "a terceira chamada não marcou as chaves obtidas");

        await AdvanceAndExpectAsync(time, manager, TimeSpan.FromSeconds(10), expectedCalls: 3);
        await AdvanceAndExpectAsync(time, manager, TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(10), expectedCalls: 4);

        await service.StopAsync(CancellationToken.None);
    }

    // O serviço só arma o timer seguinte depois de terminar a iteração; o Advance dispara
    // timers já armados. Cada chamada termina armando um timer: avança só depois de ele existir.
    private static async Task AdvanceAndExpectAsync(ManualTimeProvider time, ScriptedConfigurationManager manager, TimeSpan by, int expectedCalls)
    {
        await Poll.UntilAsync(
            () => time.TimersCreated >= manager.Calls,
            $"o serviço não armou o timer seguinte depois de {manager.Calls} chamadas (timers: {time.TimersCreated})");
        time.Advance(by);
        if (manager.Calls != expectedCalls)
        {
            await Poll.UntilAsync(() => manager.Calls == expectedCalls, $"esperava {expectedCalls} chamadas, houve {manager.Calls}");
        }

        await Task.Delay(50);
        Assert.Equal(expectedCalls, manager.Calls);
    }

    private sealed class ScriptedConfigurationManager(IssuerKeysState state, int failuresBeforeSuccess)
        : IConfigurationManager<OpenIdConnectConfiguration>
    {
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
        {
            var call = Interlocked.Increment(ref _calls);
            await Task.Delay(CallReturnDelay, cancel);
            if (call <= failuresBeforeSuccess)
            {
                throw new InvalidOperationException("emissor fora (teste)");
            }

            state.MarkObtained();
            return new OpenIdConnectConfiguration();
        }

        public void RequestRefresh()
        {
        }
    }
}
