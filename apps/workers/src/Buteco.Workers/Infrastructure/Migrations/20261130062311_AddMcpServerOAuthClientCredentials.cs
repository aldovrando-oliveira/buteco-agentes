using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Buteco.Workers.Infrastructure.Migrations
{
    /// <summary>
    /// Espelho da migração de mesmo nome de <c>apps/api</c> (change
    /// mcp-autenticacao-oauth-client-credentials, D4 e D15): <b>nunca é aplicada em runtime</b>.
    /// Só <c>apps/api</c> migra o banco compartilhado, e este contexto nunca chama
    /// <c>Database.MigrateAsync</c> — ver o comentário de <c>AppDbContext</c>. Existe para o
    /// ferramental do EF Core e para o banco das fixtures de teste de <c>apps/workers</c>.
    /// Precedente: <c>20261018042026_AddMcpServerAuthHeaderName</c>. Só acrescenta as seis colunas
    /// anuláveis do tipo OAuthClientCredentials.
    /// </summary>
    public partial class AddMcpServerOAuthClientCredentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OAuthAudience",
                table: "mcp_servers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OAuthClientAuthMethod",
                table: "mcp_servers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OAuthClientId",
                table: "mcp_servers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OAuthScope",
                table: "mcp_servers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "OAuthSendResource",
                table: "mcp_servers",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OAuthTokenUrl",
                table: "mcp_servers",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OAuthAudience",
                table: "mcp_servers");

            migrationBuilder.DropColumn(
                name: "OAuthClientAuthMethod",
                table: "mcp_servers");

            migrationBuilder.DropColumn(
                name: "OAuthClientId",
                table: "mcp_servers");

            migrationBuilder.DropColumn(
                name: "OAuthScope",
                table: "mcp_servers");

            migrationBuilder.DropColumn(
                name: "OAuthSendResource",
                table: "mcp_servers");

            migrationBuilder.DropColumn(
                name: "OAuthTokenUrl",
                table: "mcp_servers");
        }
    }
}
