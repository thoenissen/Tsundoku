using Microsoft.AspNetCore.DataProtection;

using Tsundoku.Data;

namespace Tsundoku.Server.Infrastructure.DataProtection;

/// <summary>
/// Extension methods of <see cref="IServiceCollection"/> to register ASP.NET Core Data Protection
/// </summary>
public static class DataProtectionServiceCollectionExtensions
{
    #region Constants

    /// <summary>
    /// Application name isolating the protected payloads of the application
    /// </summary>
    /// <remarks>
    /// The name is fixed so that payloads stay readable when the content root of the application changes.
    /// </remarks>
    public const string ApplicationName = "Tsundoku";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Registers ASP.NET Core Data Protection with the keys persisted in the application database
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuDataProtection(this IServiceCollection services)
    {
        services.AddDataProtection()
                .SetApplicationName(ApplicationName)
                .PersistKeysToDbContext<TsundokuDbContext>();

        return services;
    }

    #endregion // Methods
}