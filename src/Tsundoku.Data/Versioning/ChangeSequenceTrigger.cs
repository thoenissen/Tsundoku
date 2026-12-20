namespace Tsundoku.Data.Versioning;

/// <summary>
/// SQL of the database trigger that assigns <see cref="Entities.EntityBase.ChangeSequence"/>
/// </summary>
/// <remarks>
/// The trigger function first takes a transaction-scoped advisory lock and then draws the next value of the change sequence.
/// The lock is held until the transaction commits, so transactions changing synchronized entities are serialized and the order
/// of the change sequence equals the commit order. A client that pulls all changes after a cursor therefore never misses a change
/// that commits later with a smaller value.
/// </remarks>
public static class ChangeSequenceTrigger
{
    #region Constants

    /// <summary>
    /// Name of the trigger function shared by all synchronized tables
    /// </summary>
    public const string FunctionName = "set_change_sequence";

    /// <summary>
    /// Name of the trigger on every synchronized table
    /// </summary>
    public const string TriggerName = "set_change_sequence";

    /// <summary>
    /// Key of the transaction-scoped advisory lock serializing the writers of synchronized entities (ASCII <c>TSUNDOKU</c>)
    /// </summary>
    public const long LockKey = 0x5453_554E_444F_4B55;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Gets the SQL that creates or replaces the trigger function
    /// </summary>
    /// <returns>The SQL statement</returns>
    public static string GetCreateFunctionSql()
    {
        return $"""
                CREATE OR REPLACE FUNCTION {FunctionName}() RETURNS trigger
                LANGUAGE plpgsql AS
                $$
                BEGIN
                    PERFORM pg_advisory_xact_lock({LockKey});
                    NEW.change_sequence := nextval('{TsundokuDbContext.ChangeSequenceName}');
                    RETURN NEW;
                END;
                $$;
                """;
    }

    /// <summary>
    /// Gets the SQL that drops the trigger function
    /// </summary>
    /// <returns>The SQL statement</returns>
    public static string GetDropFunctionSql()
    {
        return $"DROP FUNCTION {FunctionName}();";
    }

    /// <summary>
    /// Gets the SQL that creates the trigger on a synchronized table
    /// </summary>
    /// <param name="table">Name of the table</param>
    /// <returns>The SQL statement</returns>
    public static string GetCreateTriggerSql(string table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);

        return $"CREATE TRIGGER {TriggerName} BEFORE INSERT OR UPDATE ON \"{table}\" FOR EACH ROW EXECUTE FUNCTION {FunctionName}();";
    }

    /// <summary>
    /// Gets the SQL that drops the trigger from a synchronized table
    /// </summary>
    /// <param name="table">Name of the table</param>
    /// <returns>The SQL statement</returns>
    public static string GetDropTriggerSql(string table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(table);

        return $"DROP TRIGGER {TriggerName} ON \"{table}\";";
    }

    #endregion // Methods
}