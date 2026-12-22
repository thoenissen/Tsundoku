using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Tests the parts of <see cref="CoverImageService"/> that do not access the database
/// </summary>
public sealed class CoverImageServiceTests
{
    #region Constants

    /// <summary>
    /// Address of the cover on AniList
    /// </summary>
    private const string CoverUrl = "https://s4.anilist.co/file/anilistcdn/media/manga/cover/large/bx1-AbC123.jpg";

    /// <summary>
    /// Path of the cover in a search result
    /// </summary>
    private const string CoverPath = "/api/anilist/covers/large/bx1-AbC123.jpg";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The cover of a series created from a search result is the one already loaded for the search
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesCoverIsTakenFromCache()
    {
        using (var server = new FakeCoverServer())
        {
            var data = CoverTestImages.CreateJpeg();
            var services = new ServiceCollection();

            server.Respond(CoverUrl, "image/jpeg", data);
            services.AddTsundokuCovers();
            services.AddDbContext<TsundokuDbContext>(options => options.UseTsundokuDatabase("Host=localhost;Database=unused"));
            server.ConfigureClient(services);

            await using (var provider = services.BuildServiceProvider())
            {
                var reference = AniListCoverReference.TryParsePath(CoverPath);

                Assert.NotNull(reference);

                await provider.GetRequiredService<CoverImageDownloader>()
                              .DownloadAsync(reference.SourceUrl, TestContext.Current.CancellationToken);

                await using (var scope = provider.CreateAsyncScope())
                {
                    var image = await scope.ServiceProvider
                                           .GetRequiredService<CoverImageService>()
                                           .AddFromUrlAsync(reference.SourceUrl, TestContext.Current.CancellationToken);

                    Assert.NotEqual(Guid.Empty, image.Id);
                    Assert.Equal("image/jpeg", image.ContentType);
                    Assert.Equal(data, image.Data);
                    Assert.Equal(CoverUrl, image.Source);
                    Assert.Equal(EntityState.Added,
                                 scope.ServiceProvider
                                      .GetRequiredService<TsundokuDbContext>()
                                      .Entry(image)
                                      .State);
                }
            }

            Assert.Equal([CoverUrl], server.Requests);
        }
    }

    #endregion // Methods
}