using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Pmg.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPagesAndNavigation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Menus",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Version = table.Column<Guid>(type: "uuid", nullable: false),
                    Working = table.Column<string>(type: "jsonb", nullable: false),
                    Live = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Menus", x => x.Id);
                    table.CheckConstraint("CK_MainMenu", " \"Id\" = 1 ");
                });

            migrationBuilder.CreateTable(
                name: "SchoolPages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Slug = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    AuthorId = table.Column<string>(type: "text", nullable: false),
                    EditorId = table.Column<string>(type: "text", nullable: false),
                    Working_Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Working_Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Working_Text = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: false),
                    Working_SeoTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Working_SeoDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Working_ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Working_Order = table.Column<int>(type: "integer", nullable: false),
                    Live_Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Live_Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Live_Text = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: true),
                    Live_SeoTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Live_SeoDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Live_ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Live_Order = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolPages", x => x.Id);
                    table.CheckConstraint("CK_Page_Live", " \"Live_ParentId\" <> \"Id\" ");
                    table.CheckConstraint("CK_Page_Working", " \"Working_ParentId\" <> \"Id\" ");
                    table.ForeignKey(
                        name: "FK_SchoolPages_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolPages_AspNetUsers_EditorId",
                        column: x => x.EditorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolPages_SchoolPages_Live_ParentId",
                        column: x => x.Live_ParentId,
                        principalTable: "SchoolPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolPages_SchoolPages_Working_ParentId",
                        column: x => x.Working_ParentId,
                        principalTable: "SchoolPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PageChanges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PageId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PageChanges_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PageChanges_SchoolPages_PageId",
                        column: x => x.PageId,
                        principalTable: "SchoolPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Menus",
                columns: new[] { "Id", "Live", "Version", "Working" },
                values: new object[] { 1, "[]", new Guid("dc03eaed-b282-427a-b4e8-a4bf900c05a0"), "[]" });

            migrationBuilder.CreateIndex(
                name: "IX_PageChanges_ActorId",
                table: "PageChanges",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_PageChanges_PageId",
                table: "PageChanges",
                column: "PageId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_AuthorId",
                table: "SchoolPages",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_EditorId",
                table: "SchoolPages",
                column: "EditorId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_Live_ParentId_Live_Order_Id",
                table: "SchoolPages",
                columns: new[] { "Live_ParentId", "Live_Order", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_PublishedAt_Id",
                table: "SchoolPages",
                columns: new[] { "PublishedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_Slug",
                table: "SchoolPages",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_Status",
                table: "SchoolPages",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolPages_Working_ParentId_Working_Order_Id",
                table: "SchoolPages",
                columns: new[] { "Working_ParentId", "Working_Order", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Menus");

            migrationBuilder.DropTable(
                name: "PageChanges");

            migrationBuilder.DropTable(
                name: "SchoolPages");
        }
    }
}
