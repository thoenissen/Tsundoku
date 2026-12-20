using Microsoft.EntityFrameworkCore.Migrations;

using Tsundoku.Data.Versioning;

#nullable disable

namespace Tsundoku.Data.Migrations;

/// <inheritdoc />
public partial class _20261216171258_AddChangeSequenceTrigger : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateChangeSequenceFunction();
        migrationBuilder.CreateChangeSequenceTrigger("app_users");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropChangeSequenceTrigger("app_users");
        migrationBuilder.DropChangeSequenceFunction();
    }
}