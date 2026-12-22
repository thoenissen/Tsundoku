using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Tsundoku.Data.Versioning;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261222180647_AddCollectionEntities : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "cover_images",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                                                           data = table.Column<byte[]>(type: "bytea", nullable: false),
                                                           source = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_cover_images", x => x.id);
                                                  });

        migrationBuilder.CreateTable(name: "series",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           ani_list_media_id = table.Column<int>(type: "integer", nullable: false),
                                                           type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                                                           title_romaji = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                                                           title_english = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                                                           title_native = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                                                           cover_image_id = table.Column<Guid>(type: "uuid", nullable: true),
                                                           ani_list_volume_count = table.Column<int>(type: "integer", nullable: true),
                                                           publication_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_series", x => x.id);
                                                      table.ForeignKey(name: "fk_series_cover_images_cover_image_id",
                                                                       column: x => x.cover_image_id,
                                                                       principalTable: "cover_images",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateTable(name: "editions",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           series_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                                                           language = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                                                           publisher = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                                                           is_special_edition = table.Column<bool>(type: "boolean", nullable: false),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_editions", x => x.id);
                                                      table.ForeignKey(name: "fk_editions_series_series_id",
                                                                       column: x => x.series_id,
                                                                       principalTable: "series",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateTable(name: "volumes",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           number = table.Column<decimal>(type: "numeric", nullable: false),
                                                           label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                                                           isbn = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                                                           release_date = table.Column<DateOnly>(type: "date", nullable: true),
                                                           list_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                                                           cover_image_id = table.Column<Guid>(type: "uuid", nullable: true),
                                                           status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                                                           received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_volumes", x => x.id);
                                                      table.ForeignKey(name: "fk_volumes_cover_images_cover_image_id",
                                                                       column: x => x.cover_image_id,
                                                                       principalTable: "cover_images",
                                                                       principalColumn: "id");
                                                      table.ForeignKey(name: "fk_volumes_editions_edition_id",
                                                                       column: x => x.edition_id,
                                                                       principalTable: "editions",
                                                                       principalColumn: "id");
                                                  });

        migrationBuilder.CreateChangeSequenceTrigger("cover_images");
        migrationBuilder.CreateChangeSequenceTrigger("series");
        migrationBuilder.CreateChangeSequenceTrigger("editions");
        migrationBuilder.CreateChangeSequenceTrigger("volumes");

        migrationBuilder.CreateIndex(name: "ix_cover_images_change_sequence",
                                     table: "cover_images",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_editions_change_sequence",
                                     table: "editions",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_editions_series_id",
                                     table: "editions",
                                     column: "series_id");

        migrationBuilder.CreateIndex(name: "ix_series_ani_list_media_id",
                                     table: "series",
                                     column: "ani_list_media_id",
                                     unique: true,
                                     filter: "NOT is_deleted");

        migrationBuilder.CreateIndex(name: "ix_series_change_sequence",
                                     table: "series",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_series_cover_image_id",
                                     table: "series",
                                     column: "cover_image_id");

        migrationBuilder.CreateIndex(name: "ix_volumes_change_sequence",
                                     table: "volumes",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_volumes_cover_image_id",
                                     table: "volumes",
                                     column: "cover_image_id");

        migrationBuilder.CreateIndex(name: "ix_volumes_edition_id",
                                     table: "volumes",
                                     column: "edition_id");

        migrationBuilder.CreateIndex(name: "ix_volumes_isbn",
                                     table: "volumes",
                                     column: "isbn",
                                     unique: true,
                                     filter: "isbn IS NOT NULL AND NOT is_deleted");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropChangeSequenceTrigger("volumes");
        migrationBuilder.DropChangeSequenceTrigger("editions");
        migrationBuilder.DropChangeSequenceTrigger("series");
        migrationBuilder.DropChangeSequenceTrigger("cover_images");

        migrationBuilder.DropTable(name: "volumes");

        migrationBuilder.DropTable(name: "editions");

        migrationBuilder.DropTable(name: "series");

        migrationBuilder.DropTable(name: "cover_images");
    }
}