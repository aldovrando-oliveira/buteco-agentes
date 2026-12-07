using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Buteco.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHttpTools : Migration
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "http_tools");
        }
    }
}
