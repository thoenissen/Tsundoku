using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using Tsundoku.Client.Infrastructure.Connectivity;

namespace Tsundoku.Client.Tests.Infrastructure.Connectivity;

/// <summary>
/// Tests observing the connection of the browser
/// </summary>
public sealed class ConnectivityServiceTests : ClientTestContext
{
    #region Properties

    /// <summary>
    /// Service under test
    /// </summary>
    private ConnectivityService Service => Services.GetRequiredService<ConnectivityService>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The state on startup is the one the browser reports
    /// </summary>
    /// <param name="isOnline">State of the browser</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InitialStateIsTakenFromBrowser(bool isOnline)
    {
        JSInterop.Setup<bool>(ConnectivityService.SubscribeFunction, _ => true).SetResult(isOnline);

        Assert.True(Service.IsOnline);

        await Service.InitializeAsync();

        Assert.Equal(isOnline, Service.IsOnline);

        var reference = Assert.IsType<DotNetObjectReference<ConnectivityService>>(Assert.Single(JSInterop.VerifyInvoke(ConnectivityService.SubscribeFunction).Arguments));

        Assert.Same(Service, reference.Value);
    }

    /// <summary>
    /// A changed state is visible and reported once
    /// </summary>
    [Fact]
    public void ChangeIsReported()
    {
        var observed = new List<bool>();

        Service.Changed += () => observed.Add(Service.IsOnline);

        Service.OnConnectivityChanged(true);
        Service.OnConnectivityChanged(false);
        Service.OnConnectivityChanged(false);
        Service.OnConnectivityChanged(true);

        Assert.Equal([false, true], observed);
    }

    /// <summary>
    /// If the script fails, the device counts as online, so that no feature is locked
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailingScriptKeepsOnline()
    {
        JSInterop.Setup<bool>(ConnectivityService.SubscribeFunction, _ => true).SetException(new JSException("The function does not exist."));

        await Service.InitializeAsync();

        Assert.True(Service.IsOnline);
    }

    #endregion // Methods
}