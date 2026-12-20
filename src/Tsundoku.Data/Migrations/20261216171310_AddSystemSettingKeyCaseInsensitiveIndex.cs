using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261216171310_AddSystemSettingKeyCaseInsensitiveIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Configuration keys are case-insensitive. Of several keys that only differ in casing, the ordinally smallest one is kept.
        migrationBuilder.Sql("""
                             DELETE FROM system_settings AS duplicate
                             USING system_settings AS kept
                             WHERE lower(duplicate.key) = lower(kept.key)
                               AND duplicate.key COLLATE "C" > kept.key COLLATE "C";
                             """);

        migrationBuilder.Sql("CREATE UNIQUE INDEX ix_system_settings_key_lower ON system_settings (lower(key));");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX ix_system_settings_key_lower;");
    }
}