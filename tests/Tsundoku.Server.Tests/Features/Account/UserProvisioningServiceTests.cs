using System.Security.Claims;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Account;
using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Server.Tests.Features.Account;

/// <summary>
/// Tests that <see cref="UserProvisioningService"/> creates and updates the users signing in
/// </summary>
[Trait("Category", "Integration")]
public sealed class UserProvisioningServiceTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Connection string of the application database
    /// </summary>
    private string _connectionString = string.Empty;

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UserProvisioningServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public UserProvisioningServiceTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The first sign-in creates the user with the display name and the culture
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FirstSignInCreatesUser()
    {
        var user = await ProvisionAsync(CreatePrincipal("subject-1", "Alice", "alice"), SupportedCultures.German);

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("subject-1", user.KeycloakSubject);
        Assert.Equal("Alice", user.DisplayName);
        Assert.Equal(SupportedCultures.German, user.Culture);
    }

    /// <summary>
    /// A later sign-in updates the display name but keeps the chosen culture
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LaterSignInUpdatesDisplayName()
    {
        var first = await ProvisionAsync(CreatePrincipal("subject-2", "Bob", null), SupportedCultures.German);
        var second = await ProvisionAsync(CreatePrincipal("subject-2", "Robert", null), SupportedCultures.English);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal("Robert", second.DisplayName);
        Assert.Equal(SupportedCultures.German, second.Culture);
    }

    /// <summary>
    /// Without a name claim the user name and then the subject are used as display name
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DisplayNameFallsBack()
    {
        var withUserName = await ProvisionAsync(CreatePrincipal("subject-3", null, "carol"), SupportedCultures.English);
        var withSubjectOnly = await ProvisionAsync(CreatePrincipal("subject-4", null, null), SupportedCultures.English);

        Assert.Equal("carol", withUserName.DisplayName);
        Assert.Equal("subject-4", withSubjectOnly.DisplayName);
    }

    /// <summary>
    /// A deleted user is restored on the next sign-in instead of violating the unique subject
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletedUserIsRestored()
    {
        var user = await ProvisionAsync(CreatePrincipal("subject-5", "Dave", null), SupportedCultures.English);

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

            context.AppUsers.Remove(await context.AppUsers.SingleAsync(appUser => appUser.Id == user.Id, TestContext.Current.CancellationToken));

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var restored = await ProvisionAsync(CreatePrincipal("subject-5", "Dave", null), SupportedCultures.English);

        Assert.Equal(user.Id, restored.Id);
        Assert.False(restored.IsDeleted);
    }

    /// <summary>
    /// A simultaneous first sign-in that creates the user first does not fail the other one, which uses the created user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SimultaneousFirstSignInUsesCreatedUser()
    {
        AppUser? competitor = null;

        var interceptor = new BeforeFirstSaveInterceptor(async _ => competitor = await ProvisionAsync(CreatePrincipal("subject-6", "Frank", null), SupportedCultures.German));

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var builder = new DbContextOptionsBuilder<TsundokuDbContext>();

            builder.UseTsundokuDatabase(_connectionString)
                   .AddInterceptors(scope.ServiceProvider.GetRequiredService<VersioningInterceptor>(), interceptor);

            await using (var context = new TsundokuDbContext(builder.Options))
            {
                var user = await new UserProvisioningService(context).ProvisionAsync(CreatePrincipal("subject-6", "Frank Castle", null),
                                                                                     SupportedCultures.English,
                                                                                     TestContext.Current.CancellationToken);

                Assert.NotNull(competitor);
                Assert.Equal(competitor.Id, user.Id);
                Assert.Equal("Frank Castle", user.DisplayName);
                Assert.Equal(SupportedCultures.German, user.Culture);
            }

            var stored = await scope.ServiceProvider
                                    .GetRequiredService<TsundokuDbContext>()
                                    .AppUsers
                                    .Where(appUser => appUser.KeycloakSubject == "subject-6")
                                    .ToListAsync(TestContext.Current.CancellationToken);

            Assert.Equal("Frank Castle", Assert.Single(stored).DisplayName);
        }
    }

    /// <summary>
    /// A principal without subject is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PrincipalWithoutSubjectIsRejected()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TsundokuClaimTypes.Name, "Eve")], "test"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => ProvisionAsync(principal, SupportedCultures.English));
    }

    /// <summary>
    /// Creates a principal issued by the provider
    /// </summary>
    /// <param name="subject">Subject</param>
    /// <param name="name">Display name, or <see langword="null"/> to omit the claim</param>
    /// <param name="userName">User name, or <see langword="null"/> to omit the claim</param>
    /// <returns>The principal</returns>
    private static ClaimsPrincipal CreatePrincipal(string subject, string? name, string? userName)
    {
        var claims = new List<Claim>
                     {
                         new(TsundokuClaimTypes.Subject, subject)
                     };

        if (name != null)
        {
            claims.Add(new Claim(TsundokuClaimTypes.Name, name));
        }

        if (userName != null)
        {
            claims.Add(new Claim(TsundokuClaimTypes.PreferredUserName, userName));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    /// <summary>
    /// Provisions the user of a principal
    /// </summary>
    /// <param name="principal">Principal</param>
    /// <param name="culture">Culture of a new user</param>
    /// <returns>The user</returns>
    private async Task<AppUser> ProvisionAsync(ClaimsPrincipal principal, string culture)
    {
        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<UserProvisioningService>()
                              .ProvisionAsync(principal, culture, TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _connectionString = await _database.CreateDatabaseAsync();
        _factory = new TsundokuApplicationFactory(_connectionString);
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }
    }

    #endregion // IAsyncDisposable
}