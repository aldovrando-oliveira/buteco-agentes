using System.Diagnostics;
using System.Globalization;
using Docker.DotNet;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Configurations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Buteco.Tests.Shared;

/// <summary>
/// Um servidor Postgres por processo de teste, com banco próprio por classe (change api-postgres-compartilhado, #354,
/// D2; convenção 5 do 01). O banco de uma classe é copiado de um template migrado uma vez, ou é um banco vazio do
/// <c>template1</c>, e é apagado no fim da classe. O que se compartilha é o servidor, nunca o banco.
/// </summary>
/// <remarks>
/// <para>
/// Arquivo vinculado por <c>&lt;Compile Include … Link&gt;</c> nos projetos de teste que o usam. Não conhece app
/// nenhum: a imagem e a migração do template chegam por parâmetro, e a fixture do app guarda a instância.
/// </para>
/// <para>
/// O template só é alcançável pelo <see cref="CreateFromTemplateAsync"/>: o banco vazio parte do <c>template1</c>, e
/// quem precisa do banco sem migrar não recebe o schema por engano (D6.3 da #352).
/// </para>
/// <para>
/// O servidor sobe com o rótulo do processo dono (PID, instante de início e máquina), e cada processo remove, antes de
/// subir o próprio, os servidores cujo dono não existe mais (change inbox-tests-postgres-compartilhado, #356, D3; #370).
/// O cliente Docker é o <c>Docker.DotNet.Enhanced</c>, declarado em cada projeto que vincula este arquivo: a API pública
/// do Testcontainers não lista nem remove contêiner.
/// </para>
/// </remarks>
public sealed class SharedPostgresServer
{
    /// <summary>Rótulo do contêiner, para o amostrador de conexões e para achar um contêiner deixado para trás.</summary>
    public const string Label = "buteco.tests.shared-postgres";

    /// <summary>O PID do processo de teste dono do servidor.</summary>
    public const string OwnerPidLabel = Label + ".pid";

    /// <summary>O instante de início do processo dono, em ticks UTC.</summary>
    public const string OwnerStartedLabel = Label + ".started";

    /// <summary>A máquina do processo dono.</summary>
    public const string OwnerHostLabel = Label + ".host";

    /// <summary>
    /// A diferença aceita entre o instante de início do rótulo e o lido agora: duas leituras do mesmo processo podem
    /// diferir no arredondamento, e remover o servidor de uma rodada viva é o erro perigoso (decisão do dono, D3).
    /// </summary>
    public static readonly TimeSpan OwnerStartTolerance = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Só para o diagnóstico da #370: com o caminho de um arquivo, o processo anota nele a limpeza de órfãos e o começo e
    /// o fim do descarte no <c>ProcessExit</c>. Ausente em toda outra rodada.
    /// </summary>
    public const string DiagnosticFileVariable = "BUTECO_TESTES_PG_DIAGNOSTICO";

    private const string TemplateName = "buteco_template";

    private readonly string _image;
    private readonly Func<string, Task> _migrateTemplate;
    private readonly int? _maxConnections;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private PostgreSqlContainer? _container;
    private bool _templateReady;

    /// <param name="image">A imagem do Postgres do app.</param>
    /// <param name="migrateTemplate">Migra o banco cuja connection string recebe (sem pool). Chamado uma vez, no
    /// primeiro pedido de banco do template.</param>
    /// <param name="maxConnections">O <c>max_connections</c> do servidor; nulo deixa o padrão da imagem.</param>
    public SharedPostgresServer(string image, Func<string, Task> migrateTemplate, int? maxConnections = null)
    {
        _image = image;
        _migrateTemplate = migrateTemplate;
        _maxConnections = maxConnections;
    }

    /// <summary>Se o contêiner já subiu (só sobe no primeiro pedido de banco).</summary>
    public bool IsStarted => _container is not null;

    /// <summary>O resultado da limpeza de órfãos feita na subida deste servidor.</summary>
    public OrphanCleanupResult? StartupCleanup { get; private set; }

    /// <summary>O id do contêiner do servidor. Só depois do primeiro pedido de banco.</summary>
    public string ContainerId =>
        _container?.Id ?? throw new InvalidOperationException("o servidor compartilhado ainda não subiu");

    /// <summary>
    /// A connection string sem pool do banco <c>postgres</c> do servidor, para consultar o próprio servidor (a lista
    /// de bancos, as sessões). Só depois do primeiro pedido de banco.
    /// </summary>
    public string AdminConnectionString =>
        _container is null
            ? throw new InvalidOperationException("o servidor compartilhado ainda não subiu")
            : With("postgres", pooling: false);

    /// <summary>Um banco novo, copiado do template migrado.</summary>
    public Task<SharedDatabase> CreateFromTemplateAsync() => CreateAsync(fromTemplate: true);

    /// <summary>Um banco novo e vazio, do <c>template1</c>: sem tabela nenhuma.</summary>
    public Task<SharedDatabase> CreateEmptyAsync() => CreateAsync(fromTemplate: false);

    private async Task<SharedDatabase> CreateAsync(bool fromTemplate)
    {
        await _gate.WaitAsync();
        try
        {
            await StartAsync();

            if (fromTemplate && !_templateReady)
            {
                await ExecuteAsync($"CREATE DATABASE \"{TemplateName}\";");

                // Sem pool: o CREATE DATABASE … TEMPLATE recusa template com sessão aberta.
                await _migrateTemplate(With(TemplateName, pooling: false));
                _templateReady = true;
            }

            var name = $"{(fromTemplate ? "t" : "e")}_{Guid.NewGuid():N}";
            await ExecuteAsync(fromTemplate
                ? $"CREATE DATABASE \"{name}\" TEMPLATE \"{TemplateName}\";"
                : $"CREATE DATABASE \"{name}\";");
            return new SharedDatabase(this, name, With(name, pooling: true));
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StartAsync()
    {
        if (_container is not null)
        {
            return;
        }

        // Antes de subir o próprio servidor: os de processos que já terminaram saem (#370). A linha vai à saída do teste.
        StartupCleanup = await RemoveOrphansAsync();
        Report(StartupCleanup);

        var owner = CurrentOwner();

        // As mesmas credenciais das fixtures de contêiner próprio.
        var builder = new PostgreSqlBuilder(_image)
            .WithDatabase("buteco_agents_test")
            .WithUsername("buteco")
            .WithPassword("buteco_test_password")
            .WithLabel(Label, "1")
            .WithLabel(OwnerPidLabel, owner.Pid.ToString(CultureInfo.InvariantCulture))
            .WithLabel(OwnerStartedLabel, owner.StartedUtcTicks.ToString(CultureInfo.InvariantCulture))
            .WithLabel(OwnerHostLabel, owner.Host);
        if (_maxConnections is { } maxConnections)
        {
            builder = builder.WithCommand("-c", $"max_connections={maxConnections}");
        }

        var container = builder.Build();
        await container.StartAsync();
        _container = container;

        // Com o Ryuk desligado nesta máquina, quem apaga o contêiner é o fim do processo. Quando o descarte não termina
        // (#370), a limpeza do processo seguinte remove o servidor pelo rótulo do dono.
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            WriteDiagnostic($"[{Label}] ProcessExit: descarte começou ({container.Id})");
            container.DisposeAsync().AsTask().GetAwaiter().GetResult();
            WriteDiagnostic($"[{Label}] ProcessExit: descarte terminou ({container.Id})");
        };
    }

    /// <summary>O dono deste processo: PID, instante de início em ticks UTC e máquina.</summary>
    internal static (int Pid, long StartedUtcTicks, string Host) CurrentOwner()
    {
        using var process = Process.GetCurrentProcess();
        return (process.Id, process.StartTime.ToUniversalTime().Ticks, Environment.MachineName);
    }

    /// <summary>
    /// Remove os contêineres com o <see cref="Label"/> cujo dono, nesta máquina, não é mais um processo vivo com aquele
    /// PID e com o instante de início dentro da <see cref="OwnerStartTolerance"/>. Contêiner sem os rótulos do dono, de
    /// outra máquina ou com dono vivo fica. Remover um contêiner que outro processo já removeu conta como feito.
    /// </summary>
    internal static async Task<OrphanCleanupResult> RemoveOrphansAsync(CancellationToken cancellationToken = default)
    {
        using var client = CreateDockerClient();
        var containers = await client.Containers.ListContainersAsync(
            new ContainersListParameters
            {
                All = true,
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["label"] = new Dictionary<string, bool> { [Label] = true },
                },
            },
            cancellationToken);

        var removed = new List<string>();
        var withoutOwner = 0;
        foreach (var container in containers)
        {
            var labels = container.Labels ?? new Dictionary<string, string>();
            if (!labels.TryGetValue(OwnerPidLabel, out var pidText)
                || !labels.TryGetValue(OwnerStartedLabel, out var startedText)
                || !labels.TryGetValue(OwnerHostLabel, out var host)
                || !int.TryParse(pidText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pid)
                || !long.TryParse(startedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var startedTicks))
            {
                withoutOwner++;
                continue;
            }

            if (!string.Equals(host, Environment.MachineName, StringComparison.Ordinal)
                || IsOwnerAlive(pid, new DateTime(startedTicks, DateTimeKind.Utc)))
            {
                continue;
            }

            try
            {
                await client.Containers.RemoveContainerAsync(
                    container.ID,
                    new ContainerRemoveParameters { Force = true, RemoveVolumes = true },
                    cancellationToken);
            }
            catch (DockerContainerNotFoundException)
            {
                // Outro processo removeu antes: o órfão já não existe.
            }

            removed.Add(container.ID);
        }

        return new OrphanCleanupResult(containers.Count, removed, withoutOwner);
    }

    /// <summary>
    /// Se existe um processo com o PID e com o instante de início dentro da tolerância. Um processo que existe e cujo
    /// instante não se consegue ler conta como vivo: na dúvida, o servidor fica.
    /// </summary>
    internal static bool IsOwnerAlive(int pid, DateTime startedUtc)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(pid);
        }
        catch (ArgumentException)
        {
            return false;
        }

        using (process)
        {
            DateTime actual;
            try
            {
                actual = process.StartTime.ToUniversalTime();
            }
            catch (InvalidOperationException)
            {
                // O processo terminou entre as duas leituras.
                return false;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return true;
            }

            return (actual - startedUtc).Duration() <= OwnerStartTolerance;
        }
    }

    /// <summary>O cliente Docker do mesmo endpoint que o Testcontainers usa (o <c>DOCKER_HOST</c> do Podman aqui).</summary>
    internal static DockerClient CreateDockerClient() =>
        TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder().Build();

    private static void Report(OrphanCleanupResult cleanup)
    {
        var line = $"[{Label}] limpeza de órfãos: {cleanup.Found} com o rótulo, {cleanup.Removed.Count} removidos, " +
                   $"{cleanup.WithoutOwner} sem dono registrado";
        Console.Error.WriteLine(line);
        WriteDiagnostic(line);
    }

    private static void WriteDiagnostic(string line)
    {
        if (Environment.GetEnvironmentVariable(DiagnosticFileVariable) is { Length: > 0 } path)
        {
            File.AppendAllText(path, $"{DateTime.UtcNow:O} pid={Environment.ProcessId} {line}{Environment.NewLine}");
        }
    }

    internal async Task DropAsync(string name, string connectionString)
    {
        using (var connection = new NpgsqlConnection(connectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }

        await ExecuteAsync($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE);");
    }

    private string With(string database, bool pooling) =>
        new NpgsqlConnectionStringBuilder(_container!.GetConnectionString()) { Database = database, Pooling = pooling }
            .ConnectionString;

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(With("postgres", pooling: false));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

/// <summary>
/// O banco de uma classe no servidor compartilhado. O descarte fecha o pool da connection string dele e apaga o banco
/// (<c>DROP DATABASE … WITH (FORCE)</c>): terminada a classe, o banco não existe mais e nenhuma conexão aponta para ele.
/// </summary>
public sealed class SharedDatabase : IAsyncDisposable
{
    private readonly SharedPostgresServer _server;
    private int _disposed;

    internal SharedDatabase(SharedPostgresServer server, string name, string connectionString)
    {
        _server = server;
        Name = name;
        ConnectionString = connectionString;
    }

    /// <summary>O nome do banco no servidor.</summary>
    public string Name { get; }

    /// <summary>A connection string do banco, com pool.</summary>
    public string ConnectionString { get; }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        await _server.DropAsync(Name, ConnectionString);
    }
}

/// <summary>
/// O que a limpeza de órfãos achou: os contêineres com o rótulo do servidor compartilhado, os ids dos removidos e quantos
/// não tinham os rótulos do dono (os de antes desta change, que ficam).
/// </summary>
public sealed record OrphanCleanupResult(int Found, IReadOnlyList<string> Removed, int WithoutOwner);
