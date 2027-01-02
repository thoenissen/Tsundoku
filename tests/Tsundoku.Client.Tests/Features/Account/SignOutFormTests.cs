using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Account;

/// <summary>
/// Tests signing out
/// </summary>
public sealed class SignOutFormTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// JavaScript function that removes a value from the browser storage
    /// </summary>
    private const string RemoveItemFunction = "localStorage.removeItem";

    /// <summary>
    /// Text shown while offline
    /// </summary>
    private const string OfflineText = "You are offline. This feature needs a connection to the server.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// JavaScript module of the local store
    /// </summary>
    private readonly BunitJSModuleInterop _module;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SignOutFormTests"/> class
    /// </summary>
    public SignOutFormTests()
    {
        _module = JSInterop.SetupModule(LocalStore.ModulePath);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The form is posted after all data was removed from the device, also if removing it fails
    /// </summary>
    /// <param name="isStorageFailing">Whether the browser refuses the access to its storage</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataIsRemovedBeforeSubmission(bool isStorageFailing)
    {
        if (isStorageFailing)
        {
            var exception = new JSException("The storage is not available.");

            _module.SetupVoid(LocalStore.ClearFunction).SetException(exception);
            JSInterop.SetupVoid(RemoveItemFunction, _ => true).SetException(exception);
        }

        var cut = Render<SignOutForm>();

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => JSInterop.VerifyInvoke(SignOutForm.SubmitFunction));

        // The invocations of the module are part of the ones of the runtime.
        Assert.Equal(["import", LocalStore.ClearFunction, RemoveItemFunction, SignOutForm.SubmitFunction], JSInterop.Invocations.Select(invocation => invocation.Identifier));
        Assert.Equal([CultureService.StorageKey], JSInterop.VerifyInvoke(RemoveItemFunction).Arguments);
    }

    /// <summary>
    /// A second tap while the data is being removed does not post the form again
    /// </summary>
    [Fact]
    public void SecondTapIsIgnored()
    {
        var clear = _module.SetupVoid(LocalStore.ClearFunction);
        var cut = Render<SignOutForm>();

        cut.Find("form").Submit();
        cut.Find("form").Submit();

        JSInterop.VerifyNotInvoke(SignOutForm.SubmitFunction);

        clear.SetVoidResult();

        cut.WaitForAssertion(() => JSInterop.VerifyInvoke(SignOutForm.SubmitFunction));

        _module.VerifyInvoke(LocalStore.ClearFunction, 1);
    }

    /// <summary>
    /// If the page is not left, the user can sign out again. This happens when the form could not be posted, but also after it was posted, when the
    /// user stops loading the next page.
    /// </summary>
    /// <param name="isSubmissionFailing">Whether the form cannot be posted</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignOutCanBeRepeated(bool isSubmissionFailing)
    {
        if (isSubmissionFailing)
        {
            JSInterop.SetupVoid(SignOutForm.SubmitFunction, _ => true).SetException(new JSException("The form could not be posted."));
        }

        var cut = Render<SignOutForm>();

        cut.Find("form").Submit();
        cut.WaitForAssertion(() => JSInterop.VerifyInvoke(SignOutForm.SubmitFunction, 1));

        cut.Find("form").Submit();
        cut.WaitForAssertion(() => JSInterop.VerifyInvoke(SignOutForm.SubmitFunction, 2));
    }

    /// <summary>
    /// While offline the button is disabled, says why and removes nothing, and it is enabled again when the connection returns
    /// </summary>
    /// <param name="isIconOnly">Whether only an icon is shown</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignOutNeedsConnection(bool isIconOnly)
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();
        var cut = Render<SignOutForm>(parameters => parameters.Add(form => form.IsIconOnly, isIconOnly));

        Assert.False(cut.Find("button").HasAttribute("disabled"));
        Assert.DoesNotContain(OfflineText, cut.Markup, StringComparison.Ordinal);

        connectivity.OnConnectivityChanged(false);

        cut.WaitForAssertion(() => Assert.True(cut.Find("button").HasAttribute("disabled")));

        if (isIconOnly)
        {
            Assert.Equal(OfflineText, cut.Find("button").GetAttribute("title"));
            Assert.Equal("Sign out", cut.Find("button").GetAttribute("aria-label"));
        }
        else
        {
            Assert.Equal(OfflineText, cut.Find("[role=status]").TextContent);
        }

        cut.Find("form").Submit();

        Assert.Empty(JSInterop.Invocations);

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.False(cut.Find("button").HasAttribute("disabled")));

        Assert.DoesNotContain(OfflineText, cut.Markup, StringComparison.Ordinal);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => JSInterop.VerifyInvoke(SignOutForm.SubmitFunction));
    }

    /// <summary>
    /// With waiting changes the user is asked first, and the question names their number. Nothing is removed and no form is posted if the user
    /// declines or the question cannot be asked
    /// </summary>
    /// <param name="isConfirmed">Answer of the user, or <see langword="null"/> if the question cannot be asked</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void WaitingChangesHaveToBeConfirmed(bool? isConfirmed)
    {
        var question = JSInterop.Setup<bool>(SignOutForm.ConfirmFunction, _ => true);

        if (isConfirmed == null)
        {
            question.SetException(new JSException("The dialog cannot be shown."));
        }
        else
        {
            question.SetResult(isConfirmed.Value);
        }

        Services.GetRequiredService<CollectionStore>().AddPending(SyncTestData.CreateCommandsOfEveryType().Take(3).ToList(), DateTimeOffset.UnixEpoch, null, out _);

        var cut = Render<SignOutForm>();

        cut.Find("form").Submit();

        Assert.Equal(["Changes that have not been sent yet: 3. They are lost when you sign out. Sign out anyway?"], JSInterop.VerifyInvoke(SignOutForm.ConfirmFunction).Arguments);

        if (isConfirmed == true)
        {
            cut.WaitForAssertion(() => JSInterop.VerifyInvoke(SignOutForm.SubmitFunction));
            _module.VerifyInvoke(LocalStore.ClearFunction);
        }
        else
        {
            Assert.Equal([SignOutForm.ConfirmFunction], JSInterop.Invocations.Select(invocation => invocation.Identifier));

            // The user can try it again.
            cut.Find("form").Submit();

            JSInterop.VerifyInvoke(SignOutForm.ConfirmFunction, 2);
        }
    }

    #endregion // Methods
}