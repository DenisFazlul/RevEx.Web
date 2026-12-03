using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RevEx.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConvertContentStatusToEnum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_contents_content_statuses_content_status_id",
                table: "contents");

            // Existing IDs are arbitrary. Translate by name before removing the lookup table.
            migrationBuilder.Sql(@"
UPDATE contents AS content
SET content_status_id = CASE lower(btrim(status.name::text))
    WHEN 'на проверке' THEN 1
    WHEN 'inreview' THEN 1
    WHEN 'review' THEN 1
    WHEN 'действующий' THEN 2
    WHEN 'active' THEN 2
    WHEN 'опубликовано' THEN 2
    WHEN 'published' THEN 2
    WHEN 'архивный' THEN 3
    WHEN 'archived' THEN 3
    ELSE 0
END
FROM content_statuses AS status
WHERE content.content_status_id = status.id;");

            migrationBuilder.DropTable(
                name: "content_statuses");

            migrationBuilder.DropIndex(
                name: "IX_contents_content_status_id",
                table: "contents");

            migrationBuilder.RenameColumn(
                name: "content_status_id",
                table: "contents",
                newName: "content_status");

            migrationBuilder.AddCheckConstraint(
                name: "ck_contents_content_status",
                table: "contents",
                sql: "content_status BETWEEN 0 AND 3");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_contents_content_status",
                table: "contents");

            migrationBuilder.RenameColumn(
                name: "content_status",
                table: "contents",
                newName: "content_status_id");

            migrationBuilder.CreateTable(
                name: "content_statuses",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    name = table.Column<string>(type: "citext", maxLength: 100, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_content_statuses", x => x.id);
                });

            migrationBuilder.Sql(@"
INSERT INTO content_statuses (id, name, created_at, updated_at)
VALUES (1, 'Черновик', now(), now()), (2, 'На проверке', now(), now()),
       (3, 'Действующий', now(), now()), (4, 'Архивный', now(), now());
UPDATE contents SET content_status_id = content_status_id + 1;
SELECT setval(pg_get_serial_sequence('content_statuses', 'id'), 4, true);");

            migrationBuilder.CreateIndex(
                name: "IX_contents_content_status_id",
                table: "contents",
                column: "content_status_id");

            migrationBuilder.CreateIndex(
                name: "IX_content_statuses_name",
                table: "content_statuses",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_contents_content_statuses_content_status_id",
                table: "contents",
                column: "content_status_id",
                principalTable: "content_statuses",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
