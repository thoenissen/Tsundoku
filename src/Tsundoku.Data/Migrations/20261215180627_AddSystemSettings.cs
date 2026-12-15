using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261215180627_AddSystemSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "system_settings",
                                     columns: table => new
                                                       {
                                                           key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                                                           value = table.Column<string>(type: "text", nullable: false),
                                                           is_secret = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_system_settings", x => x.key);
                                                  });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "system_settings");
    }
}