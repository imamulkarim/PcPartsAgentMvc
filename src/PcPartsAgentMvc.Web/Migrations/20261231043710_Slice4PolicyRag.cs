using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PcPartsAgentMvc.Web.Migrations
{
    /// <inheritdoc />
    public partial class Slice4PolicyRag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ChunkIndex",
                table: "PolicyChunks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PageNumber",
                table: "PolicyChunks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PdfHash",
                table: "PolicyChunks",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_PolicyChunks_PdfHash_ChunkIndex",
                table: "PolicyChunks",
                columns: new[] { "PdfHash", "ChunkIndex" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PolicyChunks_PdfHash_ChunkIndex",
                table: "PolicyChunks");

            migrationBuilder.DropColumn(
                name: "ChunkIndex",
                table: "PolicyChunks");

            migrationBuilder.DropColumn(
                name: "PageNumber",
                table: "PolicyChunks");

            migrationBuilder.DropColumn(
                name: "PdfHash",
                table: "PolicyChunks");
        }
    }
}
