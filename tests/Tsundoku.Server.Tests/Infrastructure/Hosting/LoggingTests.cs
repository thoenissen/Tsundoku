using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Hosting;

namespace Tsundoku.Server.Tests.Infrastructure.Hosting;

/// <summary>
/// Tests the logging configuration
/// </summary>
public sealed class LoggingTests
{
    #region Methods

    /// <summary>
    /// The console writes structured JSON entries with UTC timestamps
    /// </summary>
    [Fact]
    public void ConsoleWritesJson()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        builder.AddTsundokuLogging();

        using (var host = builder.Build())
        {
            var console = host.Services.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value;
            var json = host.Services.GetRequiredService<IOptions<JsonConsoleFormatterOptions>>().Value;

            Assert.Equal(ConsoleFormatterNames.Json, console.FormatterName);
            Assert.True(json.UseUtcTimestamp);
        }
    }

    #endregion // Methods
}