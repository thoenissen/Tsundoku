using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Tsundoku.Data.Versioning;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261231222706_AddVolumeReadOverride : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "volume_read_overrides",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           user_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           volume_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           is_read = table.Column<bool>(type: "boolean", nullable: false),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_volume_read_overrides", x => x.id);
                                                      table.ForeignKey(name: "fk_volume_read_overrides_app_users_user_id",
                                                                       column: x => x.user_id,
                                                                       principalTable: "app_users",
                                                                       principalColumn: "id");
                                                      table.ForeignKey(name: "fk_volume_read_overrides_volumes_volume_id",
                                                                       column: x => x.volume_id,
                                                                       principalTable: "volumes",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateChangeSequenceTrigger("volume_read_overrides");

        migrationBuilder.CreateIndex(name: "ix_volume_read_overrides_change_sequence",
                                     table: "volume_read_overrides",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_volume_read_overrides_user_id_volume_id",
                                     table: "volume_read_overrides",
                                     columns: new[] { "user_id", "volume_id" },
                                     unique: true,
                                     filter: "NOT is_deleted");

        migrationBuilder.CreateIndex(name: "ix_volume_read_overrides_volume_id",
                                     table: "volume_read_overrides",
                                     column: "volume_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropChangeSequenceTrigger("volume_read_overrides");

        migrationBuilder.DropTable(name: "volume_read_overrides");
    }
}