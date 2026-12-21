using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Buteco.Inbox.Tests.Support;

// Interceptor de comando do EF Core (extensibilidade padrão, sem
// abstração nova em produção) usado só em teste para forçar, sob
// demanda, uma falha de infraestrutura na consulta real de candidatos de
// DebounceSweepService.ProcessDueDispatchesAsync — o mesmo caminho onde o
// 57P01 real foi reproduzido (inbox-sweep-service-resiliencia, design.md).
// Arma-se com um predicado sobre o comando; a primeira execução de comando
// que o satisfaça lança e o interceptor se desarma sozinho, não afetando
// nenhuma consulta seguinte (do mesmo teste ou de outro teste da classe).
//
// O predicado, e não um fragmento do texto (change
// falha-forcada-na-consulta-de-candidatos, #61, D2): com "qualquer comando
// com pending_dispatches", a falha armada era consumida pela própria
// varredura num caminho que o caso não nomeia (a releitura do candidato ou o
// UPDATE ... RETURNING xmin da reivindicação, que o EF embrulha numa
// DbUpdateException). Reproduzido com CPU 100 na proposta da change.
public sealed class ThrowOnceOnCommandTextInterceptor : DbCommandInterceptor
{
    private Func<DbCommand, bool>? _armedPredicate;

    /// <summary>
    /// A consulta de candidatos da varredura do debounce, e só ela: um <c>SELECT</c> sobre <c>pending_dispatches</c>
    /// com o parâmetro <c>@cutoff</c>, o limite da janela calculado em <c>ProcessDueDispatchesAsync</c>. A releitura do
    /// candidato usa <c>@pendingDispatchId</c>; a consulta do recebimento filtra pela sessão; a da reconciliação, por
    /// <c>Dispatching</c>; a reivindicação é um <c>UPDATE</c>. Se a consulta mudar de forma, o predicado deixa de casar,
    /// nada é lançado e o caso reprova pelo prazo, com o nome dele, nunca aprova em silêncio (design.md, D2).
    /// </summary>
    public static bool IsSweepCandidateQuery(DbCommand command)
    {
        var text = command.CommandText;
        return text.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            && text.Contains("FROM pending_dispatches", StringComparison.Ordinal)
            && text.Contains("@cutoff", StringComparison.Ordinal);
    }

    public void ArmNextMatchingCommand(Func<DbCommand, bool> predicate) => _armedPredicate = predicate;

    /// <summary>
    /// Decide se este comando consome a falha armada, e desarma ao consumir: no máximo uma vez por armar.
    /// </summary>
    public bool TryConsume(DbCommand command)
    {
        var armedPredicate = _armedPredicate;
        if (armedPredicate is null || !armedPredicate(command))
        {
            return false;
        }

        return Interlocked.CompareExchange(ref _armedPredicate, null, armedPredicate) == armedPredicate;
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (TryConsume(command))
        {
            throw new InvalidOperationException(
                "Falha de infraestrutura forçada pelo teste (ThrowOnceOnCommandTextInterceptor).");
        }

        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
