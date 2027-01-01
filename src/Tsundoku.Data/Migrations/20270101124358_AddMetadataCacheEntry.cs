using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20270101124358_AddMetadataCacheEntry : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "metadata_cache_entries",
                                     columns: table => new
                                                       {
                                                           isbn = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                                                           content = table.Column<string>(type: "text", nullable: false),
                                                           expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_metadata_cache_entries", x => x.isbn);
                                                  });

        migrationBuilder.CreateIndex(name: "ix_metadata_cache_entries_expires_at",
                                     table: "metadata_cache_entries",
                                     column: "expires_at");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "metadata_cache_entries");
    }
}