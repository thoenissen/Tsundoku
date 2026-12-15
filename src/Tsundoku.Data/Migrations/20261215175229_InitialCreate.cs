using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261215175229_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateSequence(name: "change_sequence");

        migrationBuilder.CreateTable(name: "app_users",
                                     columns: table => new
                                                       {
                                                           id = table.Column<Guid>(type: "uuid", nullable: false),
                                                           keycloak_subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                                                           display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                                                           culture = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: false),
                                                           version = table.Column<long>(type: "bigint", nullable: false),
                                                           change_sequence = table.Column<long>(type: "bigint", nullable: false),
                                                           updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                                                           updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                                                           is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_app_users", x => x.id);
                                                  });

        migrationBuilder.CreateTable(name: "data_protection_keys",
                                     columns: table => new
                                                       {
                                                           id = table.Column<int>(type: "integer", nullable: false)
                                                                     .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                                                           friendly_name = table.Column<string>(type: "text", nullable: true),
                                                           xml = table.Column<string>(type: "text", nullable: true)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("pk_data_protection_keys", x => x.id);
                                                  });

        migrationBuilder.CreateIndex(name: "ix_app_users_change_sequence",
                                     table: "app_users",
                                     column: "change_sequence");

        migrationBuilder.CreateIndex(name: "ix_app_users_keycloak_subject",
                                     table: "app_users",
                                     column: "keycloak_subject",
                                     unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "app_users");

        migrationBuilder.DropTable(name: "data_protection_keys");

        migrationBuilder.DropSequence(name: "change_sequence");
    }
}