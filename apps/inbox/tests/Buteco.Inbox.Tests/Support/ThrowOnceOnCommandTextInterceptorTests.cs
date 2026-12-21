using Npgsql;

namespace Buteco.Inbox.Tests.Support;

// O predicado do ThrowOnceOnCommandTextInterceptor, sem host nem banco (change
// falha-forcada-na-consulta-de-candidatos, #61, D2 e D5). É o aviso mais cedo
// de uma regressão no predicado: ele afirma que só a consulta de candidatos da
// varredura casa, e que nenhum outro comando sobre pending_dispatches consome a
// falha armada. Os textos são os que o EF gerou numa rodada real do
// DebounceSweepServiceTests e do recebimento, copiados sem mudança.
//
// O limite: os textos são fixos, então este teste não vê uma mudança na
// consulta de produção. Quem pega essa mudança é o próprio
// InfrastructureFailure_DuringCandidateQuery_…, que reprova pelo prazo do
// primeiro PollUntil, com o nome dele, sem aprovar em silêncio.
public class ThrowOnceOnCommandTextInterceptorTests
{
    // DebounceSweepService.ProcessDueDispatchesAsync, a consulta de candidatos.
    private const string CandidateQuery =
        "SELECT p.\"Id\"\nFROM pending_dispatches AS p\nWHERE p.\"Status\" = 'Pending' AND p.\"LastMessageAt\" <= @cutoff AND NOT EXISTS (\n    SELECT 1\n    FROM pending_dispatches AS p0\n    WHERE p0.\"SessionId\" = p.\"SessionId\" AND p0.\"Status\" = 'Dispatching' AND p0.\"LastMessageAt\" > @inFlightCutoff)";

    public static TheoryData<string, string> OtherPendingDispatchCommands => new()
    {
        {
            "a releitura do candidato (TryDispatchAsync)",
            "SELECT p.\"Id\", p.\"AttemptCount\", p.\"ExpectedToken\", p.\"LastMessageAt\", p.\"ReconciliationClaimedAt\", p.\"SessionId\", p.\"Status\", p.\"TaskId\", p.xmin, p.\"Messages\"\nFROM pending_dispatches AS p\nWHERE p.\"Id\" = @pendingDispatchId AND p.\"Status\" = 'Pending' AND NOT EXISTS (\n    SELECT 1\n    FROM pending_dispatches AS p0\n    WHERE p0.\"SessionId\" = p.\"SessionId\" AND p0.\"Status\" = 'Dispatching' AND p0.\"LastMessageAt\" > @inFlightCutoff)\nLIMIT 1"
        },
        {
            "a reivindicação (UPDATE … RETURNING xmin)",
            "UPDATE messages SET \"DispatchStatus\" = @p0\nWHERE \"Id\" = @p1;\nUPDATE pending_dispatches SET \"ExpectedToken\" = @p2, \"Status\" = @p3\nWHERE \"Id\" = @p4 AND xmin = @p5\nRETURNING xmin;\n"
        },
        {
            "a consulta do recebimento (FindPendingAsync)",
            "SELECT p.\"Id\", p.\"AttemptCount\", p.\"ExpectedToken\", p.\"LastMessageAt\", p.\"ReconciliationClaimedAt\", p.\"SessionId\", p.\"Status\", p.\"TaskId\", p.xmin, p.\"Messages\"\nFROM pending_dispatches AS p\nWHERE p.\"SessionId\" = @sessionId AND p.\"Status\" = 'Pending'\nLIMIT 1"
        },
        {
            "a consulta do push pelo TaskId",
            "SELECT p.\"Id\", p.\"AttemptCount\", p.\"ExpectedToken\", p.\"LastMessageAt\", p.\"ReconciliationClaimedAt\", p.\"SessionId\", p.\"Status\", p.\"TaskId\", p.xmin, p.\"Messages\"\nFROM pending_dispatches AS p\nWHERE p.\"TaskId\" = @task_Id\nLIMIT 1"
        },
        {
            "a gravação do TaskId",
            "UPDATE pending_dispatches SET \"TaskId\" = @p0\nWHERE \"Id\" = @p1 AND xmin = @p2\nRETURNING xmin;\n"
        },
        {
            "a remoção da linha no desfecho",
            "UPDATE messages SET \"DispatchStatus\" = @p0\nWHERE \"Id\" = @p1;\nDELETE FROM pending_dispatches\nWHERE \"Id\" = @p2 AND xmin = @p3;\n"
        },
    };

    [Fact]
    public void IsSweepCandidateQuery_TheSweepCandidateQuery_Matches() =>
        Assert.True(ThrowOnceOnCommandTextInterceptor.IsSweepCandidateQuery(Command(CandidateQuery)));

    [Theory]
    [MemberData(nameof(OtherPendingDispatchCommands))]
    public void IsSweepCandidateQuery_AnotherCommandOnPendingDispatches_DoesNotMatch(string which, string commandText) =>
        Assert.False(ThrowOnceOnCommandTextInterceptor.IsSweepCandidateQuery(Command(commandText)), which);

    [Fact]
    public void TryConsume_ArmedOnTheCandidateQuery_LetsOtherCommandsPassAndConsumesOnlyOnce()
    {
        var interceptor = new ThrowOnceOnCommandTextInterceptor();
        interceptor.ArmNextMatchingCommand(ThrowOnceOnCommandTextInterceptor.IsSweepCandidateQuery);

        foreach (var row in OtherPendingDispatchCommands)
        {
            Assert.False(interceptor.TryConsume(Command((string)row[1])), (string)row[0]);
        }

        Assert.True(interceptor.TryConsume(Command(CandidateQuery)));
        Assert.False(interceptor.TryConsume(Command(CandidateQuery)));
    }

    [Fact]
    public void TryConsume_NotArmed_NeverConsumes() =>
        Assert.False(new ThrowOnceOnCommandTextInterceptor().TryConsume(Command(CandidateQuery)));

    private static NpgsqlCommand Command(string text) => new(text);
}
