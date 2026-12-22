using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261222193550_AddCommandLog : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "command_logs",
                                     columns: table => new
                                                       {
                                                           command_id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           applied_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_command_logs", x => x.command_id);
                                                  });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "command_logs");
    }
}