using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

using Tsundoku.Data;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Orders;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Scan;
using Tsundoku.Server.Features.Series;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Server.Features.Volumes;
using Tsundoku.Server.Tests.Data.Versioning;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Tests the execution of several commands with one database context
/// </summary>
[Trait("Category", "Integration")]
public sealed class SyncCommandExecutorTests : IClassFixture<PostgreSqlFixture>
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncCommandExecutorTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SyncCommandExecutorTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A command sees a change another writer committed after the previous command of the same request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CommandSeesChangeCommittedAfterPreviousCommand()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        await using (var context = CreateContext(connectionString))
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var create = SyncCommandFactory.CreateSeries();
        var update = SyncCommandFactory.UpdateSeries(create.EntityId, 1, "Last");
        var interceptor = new AfterFirstCommitInterceptor(cancellationToken => ChangeTitleAsync(connectionString, create.EntityId, cancellationToken));

        IReadOnlyList<SyncCommandResult> results;

        await using (var context = CreateContext(connectionString, interceptor))
        {
            results = await CreateExecutor(context).ExecuteAsync([create, update], TestContext.Current.CancellationToken);
        }

        Assert.Equal([SyncCommandStatus.Applied, SyncCommandStatus.Conflict], results.Select(result => result.Status));

        await using (var context = CreateContext(connectionString))
        {
            var series = await context.Series.SingleAsync(TestContext.Current.CancellationToken);

            Assert.Equal(("Last", 3L), (series.TitleRomaji, series.Version));
        }
    }

    /// <summary>
    /// Changes the title of a series as another writer
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="seriesId">Identifier of the series</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task ChangeTitleAsync(string connectionString, Guid seriesId, CancellationToken cancellationToken)
    {
        await using (var context = CreateContext(connectionString))
        {
            var series = await context.Series.SingleAsync(entry => entry.Id == seriesId, cancellationToken);

            series.TitleRomaji = "Other writer";

            await context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Creates an executor
    /// </summary>
    /// <param name="context">Database context shared by the commands</param>
    /// <returns>The executor</returns>
    private static SyncCommandExecutor CreateExecutor(TsundokuDbContext context)
    {
        var orderItemUpdater = new OrderItemUpdater(context);
        var readOverrideUpdater = new VolumeReadOverrideUpdater(context);
        var auditUserProvider = new FixedAuditUserProvider();

        return new SyncCommandExecutor(context,
                                       new SeriesCommandHandler(context, orderItemUpdater, readOverrideUpdater),
                                       new EditionCommandHandler(context, orderItemUpdater, readOverrideUpdater),
                                       new VolumeCommandHandler(context, orderItemUpdater, readOverrideUpdater, TimeProvider.System),
                                       new OrderCommandHandler(context),
                                       new VolumeReadOverrideCommandHandler(context, auditUserProvider),
                                       new UnresolvedScanCommandHandler(context, auditUserProvider),
                                       TimeProvider.System,
                                       auditUserProvider,
                                       NullLogger<SyncCommandExecutor>.Instance);
    }

    /// <summary>
    /// Creates a database context
    /// </summary>
    /// <param name="connectionString">Connection string of the database</param>
    /// <param name="interceptors">Additional interceptors</param>
    /// <returns>The context</returns>
    private static TsundokuDbContext CreateContext(string connectionString, params IInterceptor[] interceptors)
    {
        var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

        builder.UseTsundokuDatabase(connectionString)
               .AddInterceptors(new VersioningInterceptor(TimeProvider.System, new FixedAuditUserProvider()))
               .AddInterceptors(interceptors);

        return new TsundokuDbContext(builder.Options);
    }

    #endregion // Methods
}