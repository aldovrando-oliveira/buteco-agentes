using Buteco.Tests.Shared;

namespace Buteco.Inbox.Tests.Support;

/// <summary>
/// O banco de uma classe no servidor compartilhado, com a mesma forma que as classes já usavam do contêiner:
/// <c>fixture.Postgres.GetConnectionString()</c> (change inbox-tests-postgres-compartilhado, #356, D9). É o que mantém
/// a superfície da <see cref="PostgresOnlyFixture"/> igual, sem tocar os arquivos de classe que a usam.
/// </summary>
public sealed class ClassDatabase(SharedDatabase database)
{
    /// <summary>O nome do banco no servidor compartilhado.</summary>
    public string Name => database.Name;

    /// <summary>A connection string do banco da classe, com pool.</summary>
    public string GetConnectionString() => database.ConnectionString;

    internal ValueTask DisposeAsync() => database.DisposeAsync();
}
