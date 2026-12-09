using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Buteco.Workers.Infrastructure.Migrations
{
    /// <summary>
    /// Espelho das três migrações das Ferramentas do <c>apps/api</c> (#342, #343, #344; change
    /// execucao-de-ferramentas, D1): <b>nunca é aplicada em runtime</b>. Só <c>apps/api</c> migra o banco
    /// compartilhado, e este contexto nunca chama <c>Database.MigrateAsync</c>. Existe para o ferramental do
    /// EF Core e para o banco das fixtures de teste de <c>apps/workers</c>. Precedente:
    /// <c>20261130062311_AddMcpServerOAuthClientCredentials</c>. A coluna <c>FunctionName</c> do vínculo é
    /// propriedade-sombra no modelo: a execução lê o nome da operação.
    /// </summary>
    public partial class AddHttpToolsMirror : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "http_tools",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    BaseUrl = table.Column<string>(type: "text", nullable: false),
                    AuthType = table.Column<string>(type: "text", nullable: false),
                    EncryptedCredential = table.Column<string>(type: "text", nullable: true),
                    AuthHeaderName = table.Column<string>(type: "text", nullable: true),
                    OAuthTokenUrl = table.Column<string>(type: "text", nullable: true),
                    OAuthClientId = table.Column<string>(type: "text", nullable: true),
                    OAuthScope = table.Column<string>(type: "text", nullable: true),
                    OAuthClientAuthMethod = table.Column<string>(type: "text", nullable: true),
                    OAuthAudience = table.Column<string>(type: "text", nullable: true),
                    OAuthSendResource = table.Column<bool>(type: "boolean", nullable: true),
                    DefaultTimeoutSeconds = table.Column<int>(type: "integer", nullable: false),
                    ResponseMaxCharacters = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_http_tools", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "http_tool_operations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HttpToolId = table.Column<Guid>(type: "uuid", nullable: false),
                    Method = table.Column<string>(type: "text", nullable: false),
                    PathTemplate = table.Column<string>(type: "text", nullable: false),
                    FunctionName = table.Column<string>(type: "text", nullable: false),
                    FunctionDescription = table.Column<string>(type: "text", nullable: false),
                    AskConfirmation = table.Column<bool>(type: "boolean", nullable: false),
                    TimeoutSeconds = table.Column<int>(type: "integer", nullable: true),
                    ResponseMaxCharacters = table.Column<int>(type: "integer", nullable: true),
                    Parameters = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                    BodySchema = table.Column<string>(type: "json", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_http_tool_operations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_http_tool_operations_http_tools_HttpToolId",
                        column: x => x.HttpToolId,
                        principalTable: "http_tools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "agent_http_tool_operations",
                columns: table => new
                {
                    AgentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    FunctionName = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_agent_http_tool_operations", x => new { x.AgentId, x.OperationId });
                    table.ForeignKey(
                        name: "FK_agent_http_tool_operations_agents_AgentId",
                        column: x => x.AgentId,
                        principalTable: "agents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_agent_http_tool_operations_http_tool_operations_OperationId",
                        column: x => x.OperationId,
                        principalTable: "http_tool_operations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_agent_http_tool_operations_agent_function_name",
                table: "agent_http_tool_operations",
                columns: new[] { "AgentId", "FunctionName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_agent_http_tool_operations_OperationId",
                table: "agent_http_tool_operations",
                column: "OperationId");

            migrationBuilder.CreateIndex(
                name: "IX_http_tool_operations_tool_function_name",
                table: "http_tool_operations",
                columns: new[] { "HttpToolId", "FunctionName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_http_tool_operations_tool_method_path",
                table: "http_tool_operations",
                columns: new[] { "HttpToolId", "Method", "PathTemplate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agent_http_tool_operations");

            migrationBuilder.DropTable(
                name: "http_tool_operations");

            migrationBuilder.DropTable(
                name: "http_tools");
        }
    }
}
