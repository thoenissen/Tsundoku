using System.Security.Claims;

using Microsoft.AspNetCore.Http;

using Tsundoku.Server.Infrastructure.Authentication;

namespace Tsundoku.Server.Tests.Infrastructure.Authentication;

/// <summary>
/// Tests that changes are recorded as made by the signed-in user
/// </summary>
public sealed class HttpContextAuditUserProviderTests
{
    #region Methods

    /// <summary>
    /// The user ID of an authenticated request is returned
    /// </summary>
    [Fact]
    public void AuthenticatedUserIsReturned()
    {
        var userId = Guid.CreateVersion7();
        var identity = new ClaimsIdentity([new Claim(TsundokuClaimTypes.UserId, userId.ToString())], "test");

        Assert.Equal(userId, CreateProvider(new ClaimsPrincipal(identity)).GetCurrentUserId());
    }

    /// <summary>
    /// Outside of a request or for an anonymous request the change is made by the system
    /// </summary>
    [Fact]
    public void SystemIsReturnedWithoutAuthenticatedUser()
    {
        var anonymous = new ClaimsIdentity([new Claim(TsundokuClaimTypes.UserId, Guid.CreateVersion7().ToString())]);

        Assert.Null(new HttpContextAuditUserProvider(new HttpContextAccessor()).GetCurrentUserId());
        Assert.Null(CreateProvider(new ClaimsPrincipal(anonymous)).GetCurrentUserId());
    }

    /// <summary>
    /// Creates a provider for a request of a principal
    /// </summary>
    /// <param name="principal">Principal of the request</param>
    /// <returns>The provider</returns>
    private static HttpContextAuditUserProvider CreateProvider(ClaimsPrincipal principal)
    {
        var accessor = new HttpContextAccessor
                       {
                           HttpContext = new DefaultHttpContext
                                         {
                                             User = principal
                                         }
                       };

        return new HttpContextAuditUserProvider(accessor);
    }

    #endregion // Methods
}