using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pmg.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStorageKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                table: "NewsImages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "NewsImages" SET "StorageKey" = 'news/' || replace("Id"::text, '-', '') || '.webp';
                ALTER TABLE "NewsImages" ALTER COLUMN "StorageKey" SET NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_NewsImages_StorageKey",
                table: "NewsImages",
                column: "StorageKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NewsImages_StorageKey",
                table: "NewsImages");

            migrationBuilder.DropColumn(
                name: "StorageKey",
                table: "NewsImages");
        }
    }
}
