using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Pmg.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Slug = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DocumentFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<string>(type: "text", nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentFiles", x => x.Id);
                    table.CheckConstraint("CK_DocumentFile", " \"Size\" BETWEEN 1 AND 20971520 AND length(\"Sha256\") = 64 ");
                    table.ForeignKey(
                        name: "FK_DocumentFiles_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SchoolDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorId = table.Column<string>(type: "text", nullable: false),
                    EditorId = table.Column<string>(type: "text", nullable: false),
                    Working_Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Working_Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Working_CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Working_DocumentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Working_UploadedFileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Live_Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Live_Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Live_CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Live_DocumentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Live_UploadedFileId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchoolDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SchoolDocuments_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolDocuments_AspNetUsers_EditorId",
                        column: x => x.EditorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolDocuments_DocumentCategories_Live_CategoryId",
                        column: x => x.Live_CategoryId,
                        principalTable: "DocumentCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolDocuments_DocumentCategories_Working_CategoryId",
                        column: x => x.Working_CategoryId,
                        principalTable: "DocumentCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolDocuments_DocumentFiles_Live_UploadedFileId",
                        column: x => x.Live_UploadedFileId,
                        principalTable: "DocumentFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SchoolDocuments_DocumentFiles_Working_UploadedFileId",
                        column: x => x.Working_UploadedFileId,
                        principalTable: "DocumentFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentChanges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentChanges_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentChanges_DocumentFiles_FileId",
                        column: x => x.FileId,
                        principalTable: "DocumentFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentChanges_SchoolDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "SchoolDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentCategories_Slug",
                table: "DocumentCategories",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentChanges_ActorId",
                table: "DocumentChanges",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentChanges_DocumentId",
                table: "DocumentChanges",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentChanges_FileId",
                table: "DocumentChanges",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentFiles_OwnerId",
                table: "DocumentFiles",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentFiles_StorageKey",
                table: "DocumentFiles",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_AuthorId",
                table: "SchoolDocuments",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_EditorId",
                table: "SchoolDocuments",
                column: "EditorId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_Live_CategoryId",
                table: "SchoolDocuments",
                column: "Live_CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_Live_UploadedFileId",
                table: "SchoolDocuments",
                column: "Live_UploadedFileId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_PublishedAt_Id",
                table: "SchoolDocuments",
                columns: new[] { "PublishedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_Status",
                table: "SchoolDocuments",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_Working_CategoryId",
                table: "SchoolDocuments",
                column: "Working_CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SchoolDocuments_Working_UploadedFileId",
                table: "SchoolDocuments",
                column: "Working_UploadedFileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentChanges");

            migrationBuilder.DropTable(
                name: "SchoolDocuments");

            migrationBuilder.DropTable(
                name: "DocumentCategories");

            migrationBuilder.DropTable(
                name: "DocumentFiles");
        }
    }
}
