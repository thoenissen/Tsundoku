using System.Net;
using System.Net.Http.Json;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Base class of the tests that call the synchronization API as a signed-in user
/// </summary>
public abstract class SyncApiTestBase : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the change feed
    /// </summary>
    protected const string ChangesPath = "/api/sync/changes";

    /// <summary>
    /// Path of the commands
    /// </summary>
    protected const string CommandsPath = "/api/sync/commands";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// OpenID Connect provider configured for the server
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    /// <summary>
    /// Client of the signed-in user
    /// </summary>
    private HttpClient? _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncApiTestBase"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    protected SyncApiTestBase(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    protected TsundokuApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    /// <summary>
    /// Client of the signed-in user, which sends the anti-CSRF header
    /// </summary>
    protected HttpClient Client => _client ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates a client that sends the anti-CSRF header
    /// </summary>
    /// <returns>The client without a signed-in user</returns>
    protected HttpClient CreateAnonymousClient()
    {
        var client = Factory.CreateBrowserClient();

        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return client;
    }

    /// <summary>
    /// Creates a client of a signed-in user, which sends the anti-CSRF header
    /// </summary>
    /// <param name="name">Name of the user, also used as subject</param>
    /// <returns>The client</returns>
    protected async Task<HttpClient> CreateSignedInClientAsync(string name)
    {
        var client = CreateAnonymousClient();

        await BrowserSignIn.SignInAsync(client, _provider, name, name);

        return client;
    }

    /// <summary>
    /// Sends commands in one request
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>The results in the order of the commands</returns>
    protected async Task<IReadOnlyList<SyncCommandResult>> SendAsync(params SyncCommand[] commands)
    {
        var request = new SyncCommandsRequest
                      {
                          Commands = commands
                      };

        using (var response = await Client.PostAsJsonAsync(CommandsPath, request, TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var body = await response.Content.ReadFromJsonAsync<SyncCommandsResponse>(TestContext.Current.CancellationToken);

            Assert.NotNull(body);
            Assert.Equal(commands.Select(command => command.CommandId), body.Results.Select(result => result.CommandId));

            return body.Results;
        }
    }

    /// <summary>
    /// Sends commands in one request and asserts that all of them are applied without a conflict
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected async Task ApplyAsync(params SyncCommand[] commands)
    {
        var results = await SendAsync(commands);

        Assert.All(results, result => Assert.Equal((SyncCommandStatus.Applied, null), (result.Status, result.Error)));
    }

    /// <summary>
    /// Gets the changes since a cursor
    /// </summary>
    /// <param name="since">Cursor, or <see langword="null"/> to omit it</param>
    /// <param name="databaseId">Identifier of the database the cursor belongs to, or <see langword="null"/> to omit it</param>
    /// <returns>The changes</returns>
    protected async Task<SyncChangesResponse> GetChangesAsync(long? since = null, string? databaseId = null)
    {
        var database = databaseId == null
                           ? string.Empty
                           : $"&database={Uri.EscapeDataString(databaseId)}";

        var changes = await Client.GetFromJsonAsync<SyncChangesResponse>(since == null
                                                                             ? ChangesPath
                                                                             : FormattableString.Invariant($"{ChangesPath}?since={since}{database}"),
                                                                         TestContext.Current.CancellationToken);

        Assert.NotNull(changes);

        return changes;
    }

    /// <summary>
    /// Runs an action with the database context of the server
    /// </summary>
    /// <typeparam name="TResult">Type of the result</typeparam>
    /// <param name="action">Action</param>
    /// <returns>The result of the action</returns>
    protected async Task<TResult> UseContextAsync<TResult>(Func<TsundokuDbContext, Task<TResult>> action)
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            return await action(scope.ServiceProvider.GetRequiredService<TsundokuDbContext>());
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), _provider.CreateSettings());
        _client = await CreateSignedInClientAsync("Alice");
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();

        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }

        _provider.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IAsyncDisposable
}