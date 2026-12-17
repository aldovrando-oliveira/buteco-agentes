using System.Data.Common;
using System.Text.Json;
using Buteco.Api.Identity.Storage;
using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Xunit.Abstractions;

namespace Buteco.Api.Tests.Identity;

/// <summary>
/// A forma do plano das quatro consultas que dependem dos índices de <c>openiddict_tokens</c> e
/// <c>openiddict_authorizations</c> (change ignorados-fora-do-skip, #384, D1): um lote do <c>PruneAsync</c> de tokens,
/// o de autorizações, a revogação por autorização e a revogação por subject. Sempre ligado e sem asserção de tempo.
///
/// <para>
/// O SQL é o que os managers do OpenIddict emitem de verdade: um interceptor troca cada comando por
/// <c>EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)</c> do mesmo texto, com os mesmos parâmetros, numa transação desfeita, e
/// devolve 0 linhas afetadas (o que encerra o laço de lotes do <c>PruneAsync</c> no primeiro). Cada consulta tem de
/// usar os índices esperados, e o único <c>Seq Scan</c> aceito em <c>openiddict_tokens</c> ou
/// <c>openiddict_authorizations</c> é o nomeado para ela. O tempo vai para a saída, e a medição dele é o roteiro
/// "Medição de tempo do prune de tokens" do <c>docs/development.md</c> (D4).
/// </para>
///
/// <para>
/// Banco próprio, copiado do template migrado do servidor compartilhado do <c>apps/api</c> (D3): sem asserção de
/// tempo, a condição (e) da convenção 5 não vale para a classe. A forma depende do custo estimado, que sai das
/// estatísticas do próprio banco e da configuração do servidor, a mesma do contêiner próprio de antes.
/// </para>
/// </summary>
public class IdentityTokenPruneQueryPlanTests(ITestOutputHelper output)
{
    /// <summary>Só troca a carga (D4): não liga nem desliga caso, e não muda asserção.</summary>
    public const string TokensVariable = "BUTECO_PLANO_TOKENS";

    // A menor quantidade medida em que a forma das quatro consultas, com ANALYZE, é a mesma de 150.000 tokens (D2 e
    // "O que o apply mudou" do design da change ignorados-fora-do-skip): com 15.000, o prune de autorizações e a
    // revogação por autorização já trocam índice por Seq Scan; com 5.000, as quatro mudam.
    private const int DefaultTokens = 50_000;

    private const string Tokens = "openiddict_tokens";
    private const string Authorizations = "openiddict_authorizations";

    [Fact]
    public async Task FourQueries_UseTheExpectedIndexes_AndNoSeqScanBeyondTheTwoNamed()
    {
        var tokens = int.TryParse(Environment.GetEnvironmentVariable(TokensVariable), out var value) ? value : DefaultTokens;
        var authorizations = tokens / 100;
        output.WriteLine($"tokens: {tokens}, autorizações: {authorizations}");

        await using var database = await ApiSharedPostgres.Server.CreateFromTemplateAsync();
        var connectionString = database.ConnectionString;

        // Autorizações ad hoc de 50 usuários, um terço revogadas; tokens de 0 a 30 dias, access, refresh e id
        // intercalados, um terço de cada status. Metade passa dos 14 dias. ANALYZE no fim, como o autovacuum deixaria
        // em produção.
        await IdentityTokenSeed.ExecuteAsync(connectionString, $"""
            INSERT INTO openiddict_authorizations ("Id", "CreationDate", "Status", "Subject", "Type")
            SELECT 'auth-' || g, now() - (g % 30) * interval '1 day',
                   CASE WHEN g % 3 = 0 THEN 'revoked' ELSE 'valid' END, 'usuario-' || (g % 50), 'ad-hoc'
            FROM generate_series(1, {authorizations}) AS g;

            INSERT INTO openiddict_tokens ("Id", "AuthorizationId", "CreationDate", "ExpirationDate", "Status", "Subject", "Type")
            SELECT 'tkn-' || g, 'auth-' || (g % {authorizations} + 1),
                   now() - (g % 720) * interval '1 hour',
                   now() - (g % 720) * interval '1 hour' + CASE WHEN g % 3 = 1 THEN interval '14 days' ELSE interval '15 minutes' END,
                   CASE g % 3 WHEN 0 THEN 'valid' WHEN 1 THEN 'redeemed' ELSE 'revoked' END,
                   'usuario-' || ((g % {authorizations} + 1) % 50),
                   CASE g % 3 WHEN 0 THEN 'access_token' WHEN 1 THEN 'refresh_token' ELSE 'id_token' END
            FROM generate_series(1, {tokens}) AS g;

            ANALYZE openiddict_tokens;
            ANALYZE openiddict_authorizations;
            """);

        var explain = new ExplainInterceptor();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseButecoAgentsNpgsql(connectionString).AddInterceptors(explain));
        services.AddOpenIddict().AddCore(core => core.UseEntityFrameworkCore().UseDbContext<AppDbContext>());
        await using var provider = services.BuildServiceProvider();

        var threshold = DateTimeOffset.UtcNow - IdentityTokenPrunePolicy.MinimumAge;
        var failures = new List<string>();

        // O Seq Scan do lote de tokens é a forma do DELETE … WHERE "Id" IN (… LIMIT 1000) do OpenIddict, aceito na D6
        // da #209: um índice em "CreationDate" custaria uma escrita a mais por token emitido. O do lote de
        // autorizações é aceito pela F4b (decisão do dono, 16/12/2026), pelo mesmo motivo e pela medida.
        await Check(
            "PruneAsync de tokens (um lote)",
            (sp, ct) => sp.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(threshold, ct),
            ["PK_openiddict_tokens", "PK_openiddict_authorizations"],
            new AcceptedSeqScan(Tokens, "Hash Join", "Semi"));
        await Check(
            "PruneAsync de autorizações (um lote)",
            (sp, ct) => sp.GetRequiredService<IOpenIddictAuthorizationManager>().PruneAsync(threshold, ct),
            ["IX_openiddict_tokens_AuthorizationId"],
            new AcceptedSeqScan(Authorizations, "Nested Loop", "Anti"));
        await Check(
            "revogação por autorização",
            (sp, ct) => sp.GetRequiredService<IOpenIddictTokenManager>().RevokeByAuthorizationIdAsync("auth-7", ct),
            ["IX_openiddict_tokens_AuthorizationId", "PK_openiddict_authorizations"],
            accepted: null);
        await Check(
            "revogação por subject",
            (sp, ct) => sp.GetRequiredService<IOpenIddictTokenManager>().RevokeBySubjectAsync("usuario-7", ct),
            ["IX_openiddict_tokens_ApplicationId_Status_Subject_Type"],
            accepted: null);

        Assert.True(failures.Count == 0, string.Join("\n\n", failures));

        async Task Check(
            string name,
            Func<IServiceProvider, CancellationToken, ValueTask<long>> call,
            string[] expectedIndexes,
            AcceptedSeqScan? accepted)
        {
            explain.Plans.Clear();
            await using (var scope = provider.CreateAsyncScope())
            {
                await call(scope.ServiceProvider, CancellationToken.None);
            }

            var (sql, json) = Assert.Single(explain.Plans);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement[0];
            var nodes = PlanNode.Flatten(root.GetProperty("Plan"));
            var shape = string.Join('\n', nodes.Select(node => node.ShapeLine));

            output.WriteLine($"== {name}");
            output.WriteLine(sql);
            output.WriteLine("forma:");
            output.WriteLine(shape);
            output.WriteLine($"Execution Time: {root.GetProperty("Execution Time").GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture)} ms");

            var problems = new List<string>();
            foreach (var index in expectedIndexes.Where(index => nodes.All(node => node.IndexName != index)))
            {
                problems.Add($"o índice {index} não aparece no plano");
            }

            var seqScans = nodes.Where(node => node.NodeType == "Seq Scan" && node.RelationName is Tokens or Authorizations).ToList();
            // Exato (D1): no máximo UM nó aceito sai da lista; um segundo igual a ele continua reprovando.
            var acceptedScan = accepted is null ? null : seqScans.FirstOrDefault(accepted.Matches);
            if (acceptedScan is not null)
            {
                seqScans.Remove(acceptedScan);
            }

            foreach (var scan in seqScans)
            {
                problems.Add($"Seq Scan não aceito em {scan.RelationName} (pai: {scan.ParentDescription})");
            }

            if (problems.Count > 0)
            {
                failures.Add($"{name}: {string.Join("; ", problems)}\n{sql}\n{shape}\n{json}");
            }
        }
    }

    /// <summary>O único Seq Scan aceito numa consulta: a relação e o join que o tem como filho (D1).</summary>
    private sealed record AcceptedSeqScan(string Relation, string ParentNodeType, string ParentJoinType)
    {
        public bool Matches(PlanNode node) =>
            node.RelationName == Relation && node.ParentNodeType == ParentNodeType && node.ParentJoinType == ParentJoinType;
    }

    /// <summary>
    /// Um nó do plano, com o que a forma normalizada guarda (D2): tipo, join, relação, índice e a relação com o pai,
    /// sem custo, linhas, buffers nem tempo.
    /// </summary>
    private sealed record PlanNode(
        int Depth,
        string NodeType,
        string? JoinType,
        string? RelationName,
        string? IndexName,
        string? ParentRelationship,
        string? ParentNodeType,
        string? ParentJoinType)
    {
        public string ParentDescription => ParentNodeType is null ? "nenhum" : $"{ParentNodeType} {ParentJoinType}".Trim();

        public string ShapeLine =>
            new string(' ', Depth * 2) +
            string.Join(" | ", new[]
            {
                NodeType + (JoinType is null ? "" : $" ({JoinType})"),
                RelationName is null ? null : $"rel={RelationName}",
                IndexName is null ? null : $"idx={IndexName}",
                ParentRelationship is null ? null : $"pai={ParentRelationship}",
            }.Where(part => part is not null));

        public static List<PlanNode> Flatten(JsonElement plan)
        {
            var nodes = new List<PlanNode>();
            Walk(plan, 0, null);
            return nodes;

            void Walk(JsonElement element, int depth, PlanNode? parent)
            {
                var node = new PlanNode(
                    depth,
                    element.GetProperty("Node Type").GetString()!,
                    Text(element, "Join Type"),
                    Text(element, "Relation Name"),
                    Text(element, "Index Name"),
                    Text(element, "Parent Relationship"),
                    parent?.NodeType,
                    parent?.JoinType);
                nodes.Add(node);
                if (element.TryGetProperty("Plans", out var children))
                {
                    foreach (var child in children.EnumerateArray())
                    {
                        Walk(child, depth + 1, node);
                    }
                }
            }

            static string? Text(JsonElement element, string property) =>
                element.TryGetProperty(property, out var value) ? value.GetString() : null;
        }
    }

    private sealed class ExplainInterceptor : DbCommandInterceptor
    {
        public List<(string Sql, string Json)> Plans { get; } = [];

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var original = command.CommandText;
            await RunAsync(command.Connection!, "BEGIN", cancellationToken);

            command.CommandText = "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) " + original;
            var json = (string)(await command.ExecuteScalarAsync(cancellationToken))!;

            command.CommandText = original;
            await RunAsync(command.Connection!, "ROLLBACK", cancellationToken);

            Plans.Add((original, json));
            return InterceptionResult<int>.SuppressWithResult(0);
        }

        private static async Task RunAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
