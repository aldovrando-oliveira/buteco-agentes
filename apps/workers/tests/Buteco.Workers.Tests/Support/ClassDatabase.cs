using Buteco.Tests.Shared;

namespace Buteco.Workers.Tests.Support;

/// <summary>
/// O banco de uma classe no servidor compartilhado, com a mesma forma que as classes já usavam do contêiner:
/// <c>fixture.Postgres.GetConnectionString()</c> (change workers-postgres-compartilhado, #355, D3). É o que mantém a
/// superfície das duas fixtures igual, sem tocar os 29 arquivos que a usam.
/// </summary>
public sealed class ClassDatabase(SharedDatabase database)
{
    /// <summary>O nome do banco no servidor compartilhado.</summary>
    public string Name => database.Name;

    /// <summary>A connection string do banco da classe, com pool.</summary>
    public string GetConnectionString() => database.ConnectionString;

    internal ValueTask DisposeAsync() => database.DisposeAsync();
}
