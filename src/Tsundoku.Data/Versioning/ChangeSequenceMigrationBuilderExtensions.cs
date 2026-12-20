using Microsoft.EntityFrameworkCore.Migrations;

namespace Tsundoku.Data.Versioning;

/// <summary>
/// Extension methods of <see cref="MigrationBuilder"/> to maintain the change sequence trigger (see <see cref="ChangeSequenceTrigger"/>)
/// </summary>
/// <remarks>
/// Every migration that creates the table of a synchronized entity has to call <see cref="CreateChangeSequenceTrigger"/> for it.
/// </remarks>
public static class ChangeSequenceMigrationBuilderExtensions
{
    #region Methods

    /// <summary>
    /// Creates or replaces the trigger function shared by all synchronized tables
    /// </summary>
    /// <param name="migrationBuilder">Migration builder</param>
    /// <returns>The migration builder</returns>
    public static MigrationBuilder CreateChangeSequenceFunction(this MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(ChangeSequenceTrigger.GetCreateFunctionSql());

        return migrationBuilder;
    }

    /// <summary>
    /// Drops the trigger function shared by all synchronized tables
    /// </summary>
    /// <param name="migrationBuilder">Migration builder</param>
    /// <returns>The migration builder</returns>
    public static MigrationBuilder DropChangeSequenceFunction(this MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(ChangeSequenceTrigger.GetDropFunctionSql());

        return migrationBuilder;
    }

    /// <summary>
    /// Creates the trigger assigning the change sequence on a synchronized table
    /// </summary>
    /// <param name="migrationBuilder">Migration builder</param>
    /// <param name="table">Name of the table</param>
    /// <returns>The migration builder</returns>
    public static MigrationBuilder CreateChangeSequenceTrigger(this MigrationBuilder migrationBuilder, string table)
    {
        migrationBuilder.Sql(ChangeSequenceTrigger.GetCreateTriggerSql(table));

        return migrationBuilder;
    }

    /// <summary>
    /// Drops the trigger assigning the change sequence from a synchronized table
    /// </summary>
    /// <param name="migrationBuilder">Migration builder</param>
    /// <param name="table">Name of the table</param>
    /// <returns>The migration builder</returns>
    public static MigrationBuilder DropChangeSequenceTrigger(this MigrationBuilder migrationBuilder, string table)
    {
        migrationBuilder.Sql(ChangeSequenceTrigger.GetDropTriggerSql(table));

        return migrationBuilder;
    }

    #endregion // Methods
}