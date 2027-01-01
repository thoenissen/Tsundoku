using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Tsundoku.Data.Versioning;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20270101190603_AddUnresolvedScan : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "unresolved_scans",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           isbn = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                                                           scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           user_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           resolved_volume_id = table.Column<Guid>(type: "uuid", nullable: true),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_unresolved_scans", x => x.id);
                                                      table.ForeignKey(name: "fk_unresolved_scans_app_users_user_id",
                                                                       column: x => x.user_id,
                                                                       principalTable: "app_users",
                                                                       principalColumn: "id");
                                                      table.ForeignKey(name: "fk_unresolved_scans_volumes_resolved_volume_id",
                                                                       column: x => x.resolved_volume_id,
                                                                       principalTable: "volumes",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateChangeSequenceTrigger("unresolved_scans");

        migrationBuilder.CreateIndex(name: "ix_unresolved_scans_change_sequence",
                                     table: "unresolved_scans",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_unresolved_scans_resolved_volume_id",
                                     table: "unresolved_scans",
                                     column: "resolved_volume_id");

        migrationBuilder.CreateIndex(name: "ix_unresolved_scans_user_id",
                                     table: "unresolved_scans",
                                     column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropChangeSequenceTrigger("unresolved_scans");

        migrationBuilder.DropTable(name: "unresolved_scans");
    }
}