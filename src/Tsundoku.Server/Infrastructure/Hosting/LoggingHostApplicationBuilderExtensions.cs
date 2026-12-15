namespace Tsundoku.Server.Infrastructure.Hosting;

/// <summary>
/// Extension methods of <see cref="IHostApplicationBuilder"/> to configure logging
/// </summary>
public static class LoggingHostApplicationBuilderExtensions
{
    #region Methods

    /// <summary>
    /// Writes structured JSON log entries to the console
    /// </summary>
    /// <param name="builder">Builder of the application</param>
    /// <returns>The builder</returns>
    public static IHostApplicationBuilder AddTsundokuLogging(this IHostApplicationBuilder builder)
    {
        builder.Logging.AddJsonConsole(options =>
                                       {
                                           options.UseUtcTimestamp = true;
                                           options.TimestampFormat = "O";
                                       });

        return builder;
    }

    #endregion // Methods
}