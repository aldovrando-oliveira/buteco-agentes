using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Buteco.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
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
