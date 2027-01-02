using System.Reflection;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Layout;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Features;

/// <summary>
/// Tests that components access the collection only through the store and the dispatcher
/// </summary>
public sealed class DataAccessConventionTests
{
    #region Fields

    /// <summary>
    /// Names of the services components must not use, because they bypass the store or the dispatcher
    /// </summary>
    /// <remarks>
    /// The client does not reference the package of <c>IHttpClientFactory</c>, so the types are compared by their names.
    /// </remarks>
    private static readonly string?[] _forbiddenServices = [
                                                               "System.Net.Http.IHttpClientFactory",
                                                               typeof(HttpClient).FullName,
                                                               typeof(LocalStore).FullName,
                                                               typeof(SyncClient).FullName,
                                                               typeof(SyncService).FullName
                                                           ];

    /// <summary>
    /// Components that are allowed to use one of these services: the layout starts the first pull, and signing out removes the data from the device
    /// </summary>
    private static readonly (Type Component, Type Service)[] _exceptions = [
                                                                               (typeof(MainLayout), typeof(SyncService)),
                                                                               (typeof(SignOutForm), typeof(LocalStore))
                                                                           ];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// No component injects a service that accesses the server or the data on the device directly, except the ones that need to
    /// </summary>
    [Fact]
    public void ComponentsDoNotInjectDataAccess()
    {
        var services = GetComponents().SelectMany(component => GetInjectedServices(component).Select(service => (Component: component, Service: service)))
                                      .ToList();

        // Ensures that the search also finds the private properties generated for @inject.
        Assert.Contains((typeof(NavigationMenu), typeof(IStringLocalizer<SharedResources>)), services);

        var violations = services.Where(entry => _forbiddenServices.Contains(entry.Service.FullName))
                                 .Where(entry => _exceptions.Contains(entry) == false)
                                 .Select(entry => $"{entry.Component.FullName}: {entry.Service.Name}");

        Assert.Empty(violations);
    }

    /// <summary>
    /// Gets all components of the client
    /// </summary>
    /// <returns>The types of the components</returns>
    private static IEnumerable<Type> GetComponents()
    {
        return typeof(App).Assembly
                          .GetTypes()
                          .Where(type => type.IsAssignableTo(typeof(IComponent)));
    }

    /// <summary>
    /// Gets the types of the services injected into a component and its base types
    /// </summary>
    /// <param name="component">Type of the component</param>
    /// <returns>The types of the services</returns>
    private static IEnumerable<Type> GetInjectedServices(Type component)
    {
        var parameters = component.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                                  .SelectMany(constructor => constructor.GetParameters())
                                  .Select(parameter => parameter.ParameterType);

        // Private properties are only returned for the type declaring them, so every base type is searched.
        for (var type = component; type != null; type = type.BaseType)
        {
            var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                                 .Where(property => property.IsDefined(typeof(InjectAttribute)))
                                 .Select(property => property.PropertyType);

            parameters = parameters.Concat(properties);
        }

        return parameters;
    }

    #endregion // Methods
}