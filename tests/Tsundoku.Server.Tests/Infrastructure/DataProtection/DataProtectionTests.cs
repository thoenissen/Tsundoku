using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Tsundoku.Data;

namespace Tsundoku.Server.Tests.Infrastructure.DataProtection;

/// <summary>
/// Tests that the Data Protection keys are persisted in the database
/// </summary>
[Trait("Category", "Integration")]
public sealed class DataProtectionTests : IClassFixture<PostgreSqlFixture>
{
    #region Constants

    /// <summary>
    /// Purpose of the protector used by the tests
    /// </summary>
    private const string Purpose = "Tsundoku.Server.Tests";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DataProtectionTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public DataProtectionTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The keys are stored in the database
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task KeysAreStoredInDatabase()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var options = factory.Services.GetRequiredService<IOptions<KeyManagementOptions>>();

            Assert.IsType<EntityFrameworkCoreXmlRepository<TsundokuDbContext>>(options.Value.XmlRepository);

            factory.Services
                   .GetRequiredService<IDataProtectionProvider>()
                   .CreateProtector(Purpose)
                   .Protect("payload");

            Assert.NotEmpty(await LoadKeyIdsAsync(factory));
        }
    }

    /// <summary>
    /// Payloads protected before a restart can be unprotected after it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task KeysSurviveRestart()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        string protectedPayload;
        List<int> keyIds;

        await using (var factory = new TsundokuApplicationFactory(connectionString))
        {
            protectedPayload = factory.Services
                                      .GetRequiredService<IDataProtectionProvider>()
                                      .CreateProtector(Purpose)
                                      .Protect("payload");

            keyIds = await LoadKeyIdsAsync(factory);
        }

        await using (var factory = new TsundokuApplicationFactory(connectionString))
        {
            var payload = factory.Services
                                 .GetRequiredService<IDataProtectionProvider>()
                                 .CreateProtector(Purpose)
                                 .Unprotect(protectedPayload);

            Assert.Equal("payload", payload);
            Assert.Equal(keyIds, await LoadKeyIdsAsync(factory));
        }
    }

    /// <summary>
    /// Loads the identifiers of the keys stored in the database
    /// </summary>
    /// <param name="factory">Factory running the server</param>
    /// <returns>Identifiers of the stored keys</returns>
    private static async Task<List<int>> LoadKeyIdsAsync(TsundokuApplicationFactory factory)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .DataProtectionKeys
                              .OrderBy(key => key.Id)
                              .Select(key => key.Id)
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods
}