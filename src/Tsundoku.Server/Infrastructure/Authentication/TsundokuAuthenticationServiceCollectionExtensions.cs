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

    /// <summary>
    /// Name of the HTTP client the OpenID Connect handler uses to reach the provider
    /// </summary>
    public const string BackchannelClientName = "OpenIdConnectBackchannel";

    /// <summary>
    /// Maximum size of a response of the provider in bytes
    /// </summary>
    public const int BackchannelMaxResponseSize = 1024 * 1024;

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Lifetime of the authentication cookie, renewed while the application is used
    /// </summary>
    public static TimeSpan CookieLifetime { get; } = TimeSpan.FromDays(14);

    /// <summary>
    /// Timeout of the requests to the provider
    /// </summary>
    public static TimeSpan BackchannelTimeout { get; } = TimeSpan.FromSeconds(60);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Registers the cookie authentication and the OpenID Connect handler of the Backend-for-Frontend
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    /// <remarks>
    /// The cookie handler is the default challenge scheme, so a request that requires a signed-in user is answered with 401 without
    /// contacting the provider. Only <c>/account/login</c> challenges the OpenID Connect handler explicitly.
    /// </remarks>
    public static IServiceCollection AddTsundokuAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.Replace(ServiceDescriptor.Scoped<IAuditUserProvider, HttpContextAuditUserProvider>());

        services.AddHttpClient(BackchannelClientName,
                               client =>
                               {
                                   client.Timeout = BackchannelTimeout;
                                   client.MaxResponseContentBufferSize = BackchannelMaxResponseSize;
                                   client.DefaultRequestHeaders.UserAgent.ParseAdd("Tsundoku");
                               });

        services.AddScoped<UserProvisioningService>();
        services.AddScoped<TsundokuOpenIdConnectEvents>();
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, ConfigureOpenIdConnectOptions>();
        services.AddSingleton<OpenIdConnectOptionsInvalidator>();
        services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<OpenIdConnectOptionsInvalidator>());

        services.AddAuthentication(options =>
                                   {
                                       options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                                       options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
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