using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyPortfolio.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MusicImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Album",
                table: "PortfolioItems",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AudioSha256",
                table: "PortfolioItems",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioItems_AudioSha256",
                table: "PortfolioItems",
                column: "AudioSha256",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PortfolioItems_AudioSha256",
                table: "PortfolioItems");

            migrationBuilder.DropColumn(
                name: "Album",
                table: "PortfolioItems");

            migrationBuilder.DropColumn(
                name: "AudioSha256",
                table: "PortfolioItems");
        }
    }
}
