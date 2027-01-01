using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// API endpoints for the metadata of volumes
/// </summary>
public static class MetadataEndpoints
{
    #region Methods

    /// <summary>
    /// Maps the metadata endpoints below <c>/api/metadata</c>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the metadata endpoints</returns>
    public static RouteGroupBuilder MapMetadataEndpoints(this RouteGroupBuilder api)
    {
        var metadata = api.MapGroup("/metadata");

        metadata.MapGet("/isbn/{isbn}", FindByIsbnAsync);

        return metadata;
    }

    /// <summary>
    /// Looks up the metadata of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <param name="service">Service looking up the metadata</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The metadata; 400 if the ISBN is invalid, 404 if no provider knows it, or 502 if there is no result and a provider has failed</returns>
    private static async Task<IResult> FindByIsbnAsync(string isbn, MetadataLookupService service, CancellationToken cancellationToken)
    {
        if (Isbn13.IsValid(isbn) == false)
        {
            return Results.BadRequest();
        }

        var result = await service.FindAsync(isbn, cancellationToken);

        if (result.Metadata != null)
        {
            return Results.Ok(result.Metadata);
        }

        return result.HasFailures
                   ? Results.StatusCode(StatusCodes.Status502BadGateway)
                   : Results.NotFound();
    }

    #endregion // Methods
}