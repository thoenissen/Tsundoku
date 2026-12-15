using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Account;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Extension methods of <see cref="IServiceCollection"/> to register the authentication
/// </summary>
public static class TsundokuAuthenticationServiceCollectionExtensions
{
    #region Constants

    /// <summary>
    /// Name of the authentication cookie
    /// </summary>
    /// <remarks>
    /// The <c>__Host-</c> prefix binds the cookie to the exact host, the root path and HTTPS.
    /// </remarks>
    public const string CookieName = "__Host-Tsundoku";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Lifetime of the authentication cookie, renewed while the application is used
    /// </summary>
    public static TimeSpan CookieLifetime { get; } = TimeSpan.FromDays(14);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Registers the cookie authentication and the OpenID Connect handler of the Backend-for-Frontend
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.Replace(ServiceDescriptor.Scoped<IAuditUserProvider, HttpContextAuditUserProvider>());

        services.AddScoped<UserProvisioningService>();
        services.AddScoped<TsundokuOpenIdConnectEvents>();
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, ConfigureOpenIdConnectOptions>();
        services.AddSingleton<OpenIdConnectOptionsInvalidator>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<OpenIdConnectOptionsInvalidator>());

        services.AddAuthentication(options =>
                                   {
                                       options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                                       options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                                   })
                .AddCookie(options =>
                           {
                               options.Cookie.Name = CookieName;
                               options.Cookie.HttpOnly = true;
                               options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                               options.Cookie.SameSite = SameSiteMode.Strict;
                               options.ExpireTimeSpan = CookieLifetime;
                               options.SlidingExpiration = true;
                               options.Events.OnRedirectToLogin = context =>
                                                                  {
                                                                      context.Response.StatusCode = StatusCodes.Status401Unauthorized;

                                                                      return Task.CompletedTask;
                                                                  };
                               options.Events.OnRedirectToAccessDenied = context =>
                                                                         {
                                                                             context.Response.StatusCode = StatusCodes.Status403Forbidden;

                                                                             return Task.CompletedTask;
                                                                         };
                           })
                .AddOpenIdConnect();

        services.AddAuthorization();

        return services;
    }

    #endregion // Methods
}