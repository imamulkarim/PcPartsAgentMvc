using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcPartsAgentMvc.Web.Migrations
{
    /// <inheritdoc />
    public partial class Slice2ChatHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ChatTurns_ChatSessionId",
                table: "ChatTurns");

            migrationBuilder.AddColumn<string>(
                name: "SourceTag",
                table: "ChatTurns",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Internal");

            migrationBuilder.AddColumn<string>(
                name: "StateJson",
                table: "ChatSessions",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "ChatSessions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "New Chat");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAtUtc",
                table: "ChatSessions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.CreateIndex(
                name: "IX_ChatTurns_ChatSessionId_CreatedAtUtc_Id",
                table: "ChatTurns",
                columns: new[] { "ChatSessionId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatSessions_UpdatedAtUtc",
                table: "ChatSessions",
                column: "UpdatedAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ChatTurns_ChatSessionId_CreatedAtUtc_Id",
                table: "ChatTurns");

            migrationBuilder.DropIndex(
                name: "IX_ChatSessions_UpdatedAtUtc",
                table: "ChatSessions");

            migrationBuilder.DropColumn(
                name: "SourceTag",
                table: "ChatTurns");

            migrationBuilder.DropColumn(
                name: "StateJson",
                table: "ChatSessions");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "ChatSessions");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "ChatSessions");

            migrationBuilder.CreateIndex(
                name: "IX_ChatTurns_ChatSessionId",
                table: "ChatTurns",
                column: "ChatSessionId");
        }
    }
}
