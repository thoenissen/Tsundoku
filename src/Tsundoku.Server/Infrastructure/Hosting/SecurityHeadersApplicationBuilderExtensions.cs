namespace Tsundoku.Server.Infrastructure.Hosting;

/// <summary>
/// Extension methods of <see cref="IApplicationBuilder"/> to add the security headers
/// </summary>
public static class SecurityHeadersApplicationBuilderExtensions
{
    #region Methods

    /// <summary>
    /// Adds the security headers to every response
    /// </summary>
    /// <param name="app">Builder of the request pipeline</param>
    /// <returns>The builder</returns>
    public static IApplicationBuilder UseTsundokuSecurityHeaders(this IApplicationBuilder app)
    {
        return app.UseMiddleware<SecurityHeadersMiddleware>();
    }

    #endregion // Methods
}