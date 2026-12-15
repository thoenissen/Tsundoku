using Tsundoku.Client.Layout;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Layout;

/// <summary>
/// Tests the notice about a new version of the application
/// </summary>
public sealed class UpdateNoticeTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The notice subscribes to updates and stays hidden until an update is available
    /// </summary>
    [Fact]
    public void NoticeIsHiddenWithoutUpdate()
    {
        var cut = Render<UpdateNotice>();

        JSInterop.VerifyInvoke(UpdateNotice.SubscribeFunction);
        Assert.Empty(cut.FindAll(".update-notice"));
    }

    /// <summary>
    /// An available update shows the notice, and its button activates the new version
    /// </summary>
    [Fact]
    public void AvailableUpdateCanBeActivated()
    {
        var cut = Render<UpdateNotice>();

        cut.InvokeAsync(() => cut.Instance.OnUpdateAvailable());

        cut.WaitForAssertion(() => Assert.Contains("A new version of Tsundoku is available.", cut.Find(".update-notice").TextContent, StringComparison.Ordinal));

        cut.Find(".update-notice button").Click();

        JSInterop.VerifyInvoke(UpdateNotice.ActivateUpdateFunction);
    }

    #endregion // Methods
}