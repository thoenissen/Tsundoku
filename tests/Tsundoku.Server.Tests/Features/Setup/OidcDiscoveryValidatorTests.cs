using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Tsundoku.Server.Features.Setup;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Tests.Features.Setup;

/// <summary>
/// Tests the validation of an authority through its discovery document
/// </summary>
public sealed class OidcDiscoveryValidatorTests : IDisposable
{
    #region Fields

    /// <summary>
    /// Provider serving the discovery documents
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Client fetching the discovery documents
    /// </summary>
    private readonly HttpClient _client = new();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// A valid discovery document whose issuer matches the authority is accepted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ValidDocumentIsAccepted()
    {
        Assert.Null(await ValidateAsync(_provider.Authority));
    }

    /// <summary>
    /// An authority that cannot be reached is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreachableAuthorityIsReported()
    {
        Assert.Equal(SetupError.AuthorityUnreachable, await ValidateAsync("http://127.0.0.1:1/realms/tsundoku"));
    }

    /// <summary>
    /// A missing or malformed discovery document is reported
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(404, "")]
    [InlineData(200, "not json")]
    [InlineData(200, "[]")]
    [InlineData(200, "{\"issuer\":\"x\"}")]
    public async Task InvalidDocumentIsReported(int statusCode, string body)
    {
        _provider.StubResponse("/realms/broken/.well-known/openid-configuration", statusCode, body);

        Assert.Equal(SetupError.InvalidDiscoveryDocument, await ValidateAsync(_provider.ServerUrl + "/realms/broken"));
    }

    /// <summary>
    /// A document reporting another issuer is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IssuerMismatchIsReported()
    {
        _provider.StubDiscoveryDocument("https://auth.example.com/realms/other", "/realms/other");

        Assert.Equal(SetupError.IssuerMismatch, await ValidateAsync(_provider.ServerUrl + "/realms/other"));
    }

    /// <summary>
    /// The registered client does not follow redirects, so a redirect to a valid document is reported as invalid document
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RedirectIsNotFollowed()
    {
        _provider.StubRedirect("/realms/moved/.well-known/openid-configuration", _provider.Authority + OidcDiscoveryValidator.DiscoveryPath);

        Assert.Equal(SetupError.InvalidDiscoveryDocument, await ValidateWithRegisteredClientAsync(_provider.ServerUrl + "/realms/moved"));
    }

    /// <summary>
    /// The registered client rejects a document larger than the allowed size
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OversizedDocumentIsRejected()
    {
        _provider.StubResponse("/realms/large/.well-known/openid-configuration", 200, new string(' ', SetupExtensions.DiscoveryMaxResponseSize + 1));

        Assert.NotNull(await ValidateWithRegisteredClientAsync(_provider.ServerUrl + "/realms/large"));
    }

    /// <summary>
    /// The registered client still accepts a valid document
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RegisteredClientAcceptsValidDocument()
    {
        Assert.Null(await ValidateWithRegisteredClientAsync(_provider.Authority));
    }

    /// <summary>
    /// Validates an authority with the validator and client registered by <see cref="SetupExtensions.AddTsundokuSetup"/>
    /// </summary>
    /// <param name="authority">Authority</param>
    /// <returns>The error found, or <see langword="null"/> if the authority is valid</returns>
    private static async Task<SetupError?> ValidateWithRegisteredClientAsync(string authority)
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddTsundokuSetup();

        await using (var serviceProvider = services.BuildServiceProvider())
        {
            return await serviceProvider.GetRequiredService<OidcDiscoveryValidator>()
                                        .ValidateAsync(authority, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Validates an authority
    /// </summary>
    /// <param name="authority">Authority</param>
    /// <returns>The error found, or <see langword="null"/> if the authority is valid</returns>
    private Task<SetupError?> ValidateAsync(string authority)
    {
        return new OidcDiscoveryValidator(_client, NullLogger<OidcDiscoveryValidator>.Instance).ValidateAsync(authority, TestContext.Current.CancellationToken);
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
        _provider.Dispose();
    }

    #endregion // IDisposable
}