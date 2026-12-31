using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Tsundoku.Data.Versioning;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261231212203_AddReadingProgress : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "reading_progress",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           user_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           ani_list_media_id = table.Column<int>(type: "integer", nullable: false),
                                                           progress_volumes = table.Column<int>(type: "integer", nullable: false),
                                                           progress_chapters = table.Column<int>(type: "integer", nullable: false),
                                                           list_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                                                           synced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_reading_progress", x => x.id);
                                                      table.ForeignKey(name: "fk_reading_progress_app_users_user_id",
                                                                       column: x => x.user_id,
                                                                       principalTable: "app_users",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateChangeSequenceTrigger("reading_progress");

        migrationBuilder.CreateIndex(name: "ix_reading_progress_change_sequence",
                                     table: "reading_progress",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_reading_progress_user_id_ani_list_media_id",
                                     table: "reading_progress",
                                     columns: new[] { "user_id", "ani_list_media_id" },
                                     unique: true,
                                     filter: "NOT is_deleted");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropChangeSequenceTrigger("reading_progress");

        migrationBuilder.DropTable(name: "reading_progress");
    }
}