using Tsundoku.Data.Versioning;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Records changes as made by the signed-in user of the current request, or by the system outside of a request
/// </summary>
public sealed class HttpContextAuditUserProvider : IAuditUserProvider
{
    #region Fields

    /// <summary>
    /// Provides the context of the current request
    /// </summary>
    private readonly IHttpContextAccessor _httpContextAccessor;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpContextAuditUserProvider"/> class
    /// </summary>
    /// <param name="httpContextAccessor">Provides the context of the current request</param>
    public HttpContextAuditUserProvider(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    #endregion // Constructor

    #region IAuditUserProvider

    /// <inheritdoc/>
    public Guid? GetCurrentUserId()
    {
        return _httpContextAccessor.HttpContext?.User.GetUserId();
    }

    #endregion // IAuditUserProvider
}