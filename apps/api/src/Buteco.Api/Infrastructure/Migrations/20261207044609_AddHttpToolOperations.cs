using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Buteco.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHttpToolOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "http_tool_operations");
        }
    }
}
