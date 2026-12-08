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
/// </remarks>
public sealed class SharedPostgresServer
{
    /// <summary>Rótulo do contêiner, para o amostrador de conexões e para achar um contêiner deixado para trás.</summary>
    public const string Label = "buteco.tests.shared-postgres";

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

        // As mesmas credenciais das fixtures de contêiner próprio.
        var builder = new PostgreSqlBuilder(_image)
            .WithDatabase("buteco_agents_test")
            .WithUsername("buteco")
            .WithPassword("buteco_test_password")
            .WithLabel(Label, "1");
        if (_maxConnections is { } maxConnections)
        {
            builder = builder.WithCommand("-c", $"max_connections={maxConnections}");
        }

        var container = builder.Build();
        await container.StartAsync();
        _container = container;

        // Com o Ryuk desligado nesta máquina, quem apaga o contêiner é o fim do processo. Um processo morto à força o
        // deixa para trás, e o rótulo serve para achá-lo.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => container.DisposeAsync().AsTask().GetAwaiter().GetResult();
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
