using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Tests that the upload endpoint rejects invalid requests before it uses the database
/// </summary>
public sealed class CoverEndpointsTests : IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Application with the cover endpoints
    /// </summary>
    private readonly WebApplication _application;

    /// <summary>
    /// Length declared by the last request
    /// </summary>
    private long? _declaredLength;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverEndpointsTests"/> class
    /// </summary>
    public CoverEndpointsTests()
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddTsundokuCovers();
        builder.Services.AddDbContext<TsundokuDbContext>(options => options.UseTsundokuDatabase("Host=localhost;Database=unused"));

        _application = builder.Build();
        _application.Use((context, next) =>
                         {
                             _declaredLength = context.Request.ContentLength;

                             return next(context);
                         });
        _application.MapGroup("/api")
                    .MapCoverEndpoints();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// An oversized upload is rejected, whether or not the request declares its length
    /// </summary>
    /// <param name="sendLength">Whether the request declares its length</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OversizedUploadIsRejected(bool sendLength)
    {
        var data = CoverTestImages.CreateJpeg(CoverExtensions.MaxImageSize + 1);

        using (HttpContent content = sendLength
                                         ? new ByteArrayContent(data)
                                         : new StreamContent(PipeReader.Create(new MemoryStream(data)).AsStream()))
        {
            await AssertUploadAsync(Guid.CreateVersion7(), content, "image/jpeg", HttpStatusCode.RequestEntityTooLarge);
        }

        Assert.Equal(sendLength ? data.Length : null, _declaredLength);
    }

    /// <summary>
    /// An upload of another type is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherTypeIsRejected()
    {
        using (var content = new ByteArrayContent(CoverTestImages.CreateJpeg()))
        {
            await AssertUploadAsync(Guid.CreateVersion7(), content, "text/html", HttpStatusCode.UnsupportedMediaType);
        }
    }

    /// <summary>
    /// An upload without an image is rejected
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EmptyBodyIsRejected()
    {
        using (var content = new ByteArrayContent([]))
        {
            await AssertUploadAsync(Guid.CreateVersion7(), content, "image/jpeg", HttpStatusCode.UnsupportedMediaType);
        }
    }

    /// <summary>
    /// The identifier of an upload has to be a UUID v7
    /// </summary>
    /// <param name="id">Identifier</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("0b7c4f0e-6a5d-4a3e-9b1f-2c8d7e6f5a4b")]
    public async Task OtherIdentifierIsRejected(string id)
    {
        using (var content = new ByteArrayContent(CoverTestImages.CreateJpeg()))
        {
            await AssertUploadAsync(Guid.Parse(id), content, "image/jpeg", HttpStatusCode.BadRequest);
        }
    }

    /// <summary>
    /// Uploads a file and checks the status code of the response
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <param name="content">Content of the file</param>
    /// <param name="contentType">Declared media type</param>
    /// <param name="expected">Expected status code</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertUploadAsync(Guid id, HttpContent content, string contentType, HttpStatusCode expected)
    {
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        using (var client = _application.GetTestClient())
        {
            using (var response = await client.PutAsync($"/api/covers/{id}", content, TestContext.Current.CancellationToken))
            {
                Assert.Equal(expected, response.StatusCode);
            }
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await _application.StartAsync(TestContext.Current.CancellationToken);
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
    }

    #endregion // IAsyncDisposable
}