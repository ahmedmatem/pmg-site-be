using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Pmg.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSchoolEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EventCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Slug = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SchoolEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorId = table.Column<string>(type: "text", nullable: false),
                    EditorId = table.Column<string>(type: "text", nullable: false),
                    Working_Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Working_Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Working_Text = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: false),
                    Working_CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Working_Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Working_Start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Working_End = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Live_Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Live_Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Live_Text = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: true),
                    Live_CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Live_Location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Live_Start = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Live_End = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolEvents", x => x.Id);
                    table.CheckConstraint("CK_Event_Live", " \"Live_End\" > \"Live_Start\" ");
                    table.CheckConstraint("CK_Event_Working", " \"Working_End\" > \"Working_Start\" ");
                    table.ForeignKey(
                        name: "FK_SchoolEvents_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolEvents_AspNetUsers_EditorId",
                        column: x => x.EditorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolEvents_EventCategories_Live_CategoryId",
                        column: x => x.Live_CategoryId,
                        principalTable: "EventCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolEvents_EventCategories_Working_CategoryId",
                        column: x => x.Working_CategoryId,
                        principalTable: "EventCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventChanges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EventChanges_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EventChanges_SchoolEvents_EventId",
                        column: x => x.EventId,
                        principalTable: "SchoolEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EventCategories_Slug",
                table: "EventCategories",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EventChanges_ActorId",
                table: "EventChanges",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_EventChanges_EventId",
                table: "EventChanges",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_AuthorId",
                table: "SchoolEvents",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_EditorId",
                table: "SchoolEvents",
                column: "EditorId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Live_CategoryId",
                table: "SchoolEvents",
                column: "Live_CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Live_End",
                table: "SchoolEvents",
                column: "Live_End");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Live_Start_Id",
                table: "SchoolEvents",
                columns: new[] { "Live_Start", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_PublishedAt_Id",
                table: "SchoolEvents",
                columns: new[] { "PublishedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Status",
                table: "SchoolEvents",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Working_CategoryId",
                table: "SchoolEvents",
                column: "Working_CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Working_End",
                table: "SchoolEvents",
                column: "Working_End");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolEvents_Working_Start_Id",
                table: "SchoolEvents",
                columns: new[] { "Working_Start", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EventChanges");

            migrationBuilder.DropTable(
                name: "SchoolEvents");

            migrationBuilder.DropTable(
                name: "EventCategories");
        }
    }
}
