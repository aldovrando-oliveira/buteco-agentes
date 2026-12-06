using Buteco.Api.Infrastructure;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.Tests.Support;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Buteco.Api.Tests;

/// <summary>
/// A migração `AddMcpServerOAuthClientCredentials` (change mcp-autenticacao-oauth-client-credentials,
/// D4 e D15; tarefa 2.5) contra um <c>McpServer</c> gravado antes das colunas: as seis são aditivas e
/// anuláveis, sem backfill, e a linha antiga é lida com o mesmo tipo, a mesma credencial e as seis
/// nulas.
/// </summary>
[Collection(MigrationPostgresCollection.Name)]
public class McpServerOAuthMigrationTests(MigrationPostgresFixture postgres)
{
    private const string PreviousMigrationId = "20261119211338_AddLlmEnabledModels";

    [Fact]
    public async Task AServerSavedBeforeTheMigration_ReadsTheSixColumnsAsNull()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseButecoAgentsNpgsql(await postgres.CreateDatabaseAsync())
            .Options;

        await using (var dbContext = new AppDbContext(options))
        {
            await dbContext.GetService<IMigrator>().MigrateAsync(PreviousMigrationId, CancellationToken.None);
        }

        var mcpServerId = Guid.NewGuid();

        await using (var dbContext = new AppDbContext(options))
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO mcp_servers ("Id", "Name", "Description", "Url", "AuthType", "EncryptedCredential", "AuthHeaderName", "IsActive", "CreatedAt", "UpdatedAt")
                VALUES ({mcpServerId}, 'MCP Pré-Existente', 'Descrição', 'https://mcp.example.com', 'CustomHeader', 'cifra-anterior', 'X-API-TOKEN', true, now(), now())
                """);
        }

        await using (var dbContext = new AppDbContext(options))
        {
            await dbContext.GetService<IMigrator>().MigrateAsync(null!, CancellationToken.None);
        }

        await using (var dbContext = new AppDbContext(options))
        {
            var mcpServer = await dbContext.McpServers.SingleAsync(server => server.Id == mcpServerId);

            Assert.Equal(OutboundAuthType.CustomHeader, mcpServer.AuthType);
            Assert.Equal("cifra-anterior", mcpServer.EncryptedCredential);
            Assert.Equal("X-API-TOKEN", mcpServer.AuthHeaderName);
            Assert.Null(mcpServer.OAuthTokenUrl);
            Assert.Null(mcpServer.OAuthClientId);
            Assert.Null(mcpServer.OAuthScope);
            Assert.Null(mcpServer.OAuthClientAuthMethod);
            Assert.Null(mcpServer.OAuthAudience);
            Assert.Null(mcpServer.OAuthSendResource);
        }
    }
}
