using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the tile of a volume
/// </summary>
public sealed class VolumeTileTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The tile shows the number and names the status for everyone who sees neither its color nor its icon
    /// </summary>
    /// <param name="status">Status of the volume</param>
    /// <param name="expectedText">Expected text of the status</param>
    /// <param name="expectedClass">Expected class carrying the color</param>
    [Theory]
    [InlineData(VolumeStatus.NotOwned, "Not owned", "volume-tile--not-owned")]
    [InlineData(VolumeStatus.Wishlist, "Wishlist", "volume-tile--wishlist")]
    [InlineData(VolumeStatus.Ordered, "Ordered", "volume-tile--ordered")]
    [InlineData(VolumeStatus.Received, "Received", "volume-tile--received")]
    public void TileShowsNumberAndStatus(VolumeStatus status, string expectedText, string expectedClass)
    {
        var tile = RenderTile(CreateVolume(12) with
                                               {
                                                   Status = status
                                               });
        var element = tile.Find(".volume-tile");

        Assert.Equal("12", tile.Find(".volume-tile__text").TextContent);
        Assert.Equal(expectedText, tile.Find(".visually-hidden").TextContent);
        Assert.Equal($"12 – {expectedText}", element.GetAttribute("title"));
        Assert.Contains(expectedClass, element.ClassList);
        Assert.Single(tile.FindAll("svg"));
    }

    /// <summary>
    /// Every status has its own icon
    /// </summary>
    [Fact]
    public void EveryStatusHasOwnIcon()
    {
        var icons = Enum.GetValues<VolumeStatus>()
                        .Select(status => RenderTile(CreateVolume(1) with
                                                                     {
                                                                         Status = status
                                                                     }))
                        .Select(tile => tile.Find("svg").InnerHtml)
                        .ToList();

        Assert.All(icons, icon => Assert.False(string.IsNullOrWhiteSpace(icon)));
        Assert.Equal(icons.Count, icons.Distinct().Count());
    }

    /// <summary>
    /// A pre-ordered volume has its own text and icon, but the color of its status
    /// </summary>
    /// <param name="isSelecting">Whether the tile selects the volume</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreOrderedVolumeHasOwnTextAndIcon(bool isSelecting)
    {
        UseTime(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));

        var icons = Enum.GetValues<VolumeStatus>()
                        .Select(status => RenderTile(CreateVolume(12) with
                                                                      {
                                                                          Status = status
                                                                      }))
                        .Select(tile => tile.Find("svg").InnerHtml)
                        .ToList();
        var tile = Render<VolumeTile>(parameters => parameters.Add(component => component.Volume, CreatePreOrderedVolume())
                                                              .Add(component => component.IsSelecting, isSelecting));
        var element = tile.Find(".volume-tile");

        Assert.Equal("Pre-ordered", tile.Find(".visually-hidden").TextContent);
        Assert.Equal("12 – Pre-ordered", element.GetAttribute("title"));
        Assert.Contains("volume-tile--ordered", element.ClassList);
        Assert.False(string.IsNullOrWhiteSpace(tile.Find("svg").InnerHtml));
        Assert.DoesNotContain(tile.Find("svg").InnerHtml, icons);
    }

    /// <summary>
    /// The same volume is ordered instead of pre-ordered as soon as its release date begins in the configured time zone
    /// </summary>
    [Fact]
    public void PreOrderEndsOnReleaseDate()
    {
        var timeProvider = UseTime(new DateTimeOffset(2026, 12, 24, 22, 59, 59, TimeSpan.Zero));
        var volume = CreatePreOrderedVolume();

        Assert.Equal("Pre-ordered", RenderTile(volume).Find(".visually-hidden").TextContent);

        timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal("Ordered", RenderTile(volume).Find(".visually-hidden").TextContent);
    }

    /// <summary>
    /// The label is shown instead of the number unless it is blank
    /// </summary>
    /// <param name="label">Label</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData("Artbook", "Artbook")]
    [InlineData(" ", "1")]
    [InlineData(null, "1")]
    public void LabelReplacesNumber(string? label, string expected)
    {
        var tile = RenderTile(CreateVolume(1.0m) with
                                                 {
                                                     Label = label
                                                 });

        Assert.Equal(expected, tile.Find(".volume-tile__text").TextContent);
    }

    /// <summary>
    /// A fractional number has the format of the current culture
    /// </summary>
    /// <param name="culture">Culture</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData("en", "2.5")]
    [InlineData("de", "2,5")]
    public void NumberFollowsCulture(string culture, string expected)
    {
        var previousCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            Assert.Equal(expected, RenderTile(CreateVolume(2.50m)).Find(".volume-tile__text").TextContent);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    /// <summary>
    /// The tile opens the volume
    /// </summary>
    [Fact]
    public void TileLinksToVolume()
    {
        var volume = CreateVolume(1);
        var tile = RenderTile(volume);

        Assert.Equal($"volumes/{volume.Id}", tile.Find("a").GetAttribute("href"));
        Assert.Empty(tile.FindAll("button"));
    }

    /// <summary>
    /// While volumes are selected, the tile is a button that reports whether it is selected
    /// </summary>
    /// <param name="isSelected">Whether the volume is selected</param>
    /// <param name="expected">Expected state of the button</param>
    [Theory]
    [InlineData(false, "false")]
    [InlineData(true, "true")]
    public void TileIsToggleWhileSelecting(bool isSelected, string expected)
    {
        var toggled = 0;
        var tile = Render<VolumeTile>(parameters => parameters.Add(component => component.Volume, CreateVolume(1))
                                                              .Add(component => component.IsSelecting, true)
                                                              .Add(component => component.IsSelected, isSelected)
                                                              .Add(component => component.OnToggled, EventCallback.Factory.Create(this, () => toggled++)));
        var button = tile.Find("button");

        Assert.Equal(expected, button.GetAttribute("aria-pressed"));
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Empty(tile.FindAll("a"));

        button.Click();

        Assert.Equal(1, toggled);
    }

    /// <summary>
    /// The avatars of the users who have read the volume are followed by the ones who are currently reading it, whom a book marks. Users who
    /// have not read the volume are not shown. The names are part of the tooltip and of the text for assistive technologies
    /// </summary>
    /// <param name="isSelecting">Whether the tile selects the volume</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadersAreShown(bool isSelecting)
    {
        var alice = SyncTestData.CreateUser("Alice") with
                                                     {
                                                         AvatarImageId = Guid.CreateVersion7()
                                                     };
        var tile = Render<VolumeTile>(parameters => parameters.Add(component => component.Volume, CreateVolume(12))
                                                              .Add(component => component.IsSelecting, isSelecting)
                                                              .Add(component => component.ReadStates,
                                                                   [
                                                                       CreateReadState(SyncTestData.CreateUser("Carol"), ReadState.CurrentlyReading),
                                                                       CreateReadState(alice, ReadState.Read),
                                                                       CreateReadState(SyncTestData.CreateUser("Dave"), ReadState.Unread),
                                                                       CreateReadState(SyncTestData.CreateUser(" bob"), ReadState.Read)
                                                                   ]));
        var avatars = tile.FindAll(".volume-readers .user-avatar");
        var current = tile.Find(".volume-readers__current");

        Assert.Equal([string.Empty, "B", "C"], avatars.Select(avatar => avatar.TextContent));
        Assert.Equal($"api/covers/{alice.AvatarImageId}", avatars[0].GetAttribute("src"));
        Assert.Equal("C", current.TextContent.Trim());
        Assert.Single(tile.FindAll(".volume-readers svg"));
        Assert.Single(current.QuerySelectorAll("svg"));
        Assert.Equal("12 – Not owned – Read by Alice,  bob – Currently being read by Carol", tile.Find(".volume-tile").GetAttribute("title"));
        Assert.Equal("Not owned. Read by Alice,  bob. Currently being read by Carol", tile.Find(".visually-hidden").TextContent);
    }

    /// <summary>
    /// A tile without readers looks like one that does not show them
    /// </summary>
    [Fact]
    public void TileWithoutReadersIsUnchanged()
    {
        var volume = CreateVolume(12);
        var tile = Render<VolumeTile>(parameters => parameters.Add(component => component.Volume, volume)
                                                              .Add(component => component.ReadStates, [CreateReadState(SyncTestData.CreateUser("Alice"), ReadState.Unread)]));

        Assert.Empty(tile.FindAll(".volume-readers"));
        Assert.Equal(RenderTile(volume).Markup, tile.Markup);
    }

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="number">Number of the volume</param>
    /// <returns>The volume</returns>
    private static VolumeDto CreateVolume(decimal number)
    {
        return SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()), number);
    }

    /// <summary>
    /// Creates the read state of a user
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="state">Read state</param>
    /// <returns>The read state</returns>
    private static VolumeReadState CreateReadState(UserDto user, ReadState state)
    {
        return new VolumeReadState
               {
                   User = user,
                   State = state
               };
    }

    /// <summary>
    /// Creates an ordered volume that is released on December 25, 2026
    /// </summary>
    /// <returns>The volume</returns>
    private static VolumeDto CreatePreOrderedVolume()
    {
        return CreateVolume(12) with
                                {
                                    Status = VolumeStatus.Ordered,
                                    ReleaseDate = new DateOnly(2026, 12, 25)
                                };
    }

    /// <summary>
    /// Sets the time and loads the configured time zone
    /// </summary>
    /// <param name="now">Current time</param>
    /// <returns>Provider of the time, which only passes when a test advances it</returns>
    private FakeTimeProvider UseTime(DateTimeOffset now)
    {
        var timeProvider = new FakeTimeProvider(now);

        Services.AddSingleton<TimeProvider>(timeProvider);
        Services.GetRequiredService<CollectionStore>().ApplyChanges(SyncTestData.CreateChanges(1), []);

        return timeProvider;
    }

    /// <summary>
    /// Renders the tile of a volume outside of the selection mode
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns>The rendered tile</returns>
    private IRenderedComponent<VolumeTile> RenderTile(VolumeDto volume)
    {
        return Render<VolumeTile>(parameters => parameters.Add(component => component.Volume, volume));
    }

    #endregion // Methods
}