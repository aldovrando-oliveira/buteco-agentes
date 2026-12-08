using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Buteco.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAgentHttpToolOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "agent_http_tool_operations");
        }
    }
}
