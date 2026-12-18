using EasyPeasy;
using EasyPeasy.Attributes;

namespace Greengrocer;

/// <summary>The product catalogue. Every request also carries the fixed X-Api-Version header.</summary>
[Path("/products"), Header("X-Api-Version", "1")]
public interface ICatalogApi
{
    // Path parameter. A 404 throws ApiException.
    [GET("/{id}")]
    Task<Product> GetAsync([PathParam] int id, CancellationToken cancellationToken = default);

    // The same endpoint, but the status comes back as a value instead of an exception.
    [GET("/{id}")]
    Task<ApiResponse<Product>> TryGetAsync([PathParam] int id, CancellationToken cancellationToken = default);

    // HEAD: no body, just the status and headers (here, the ETag).
    [HEAD("/{id}")]
    Task<ApiResponse> CheckAsync([PathParam] int id, CancellationToken cancellationToken = default);

    // Query parameters. Nulls are left out; arrays repeat the key (?tag=a&tag=b).
    [GET]
    Task<List<Product>> FindAsync(
        [QueryParam] string? name = null,
        [QueryParam("tag")] string[]? tags = null,
        CancellationToken cancellationToken = default);

    // A query object: each property of the filter becomes a query parameter.
    [GET("/search")]
    Task<Page<Product>> SearchAsync([QueryObject] ProductFilter filter, CancellationToken cancellationToken = default);

    // JSON body. ApiResponse<T> gives access to the Location header of the 201 response.
    [POST]
    Task<ApiResponse<Product>> CreateAsync(NewProduct product, CancellationToken cancellationToken = default);

    // Header parameter for optimistic concurrency. A stale ETag gets 412 Precondition Failed.
    [PUT("/{id}")]
    Task<Product> UpdateAsync(
        [PathParam] int id,
        NewProduct product,
        [HeaderParam("If-Match")] string etag,
        CancellationToken cancellationToken = default);

    // Form body (application/x-www-form-urlencoded), and a ValueTask result.
    [PATCH("/{id}/price")]
    ValueTask<Product> SetPriceAsync([PathParam] int id, [FormParam] decimal price, CancellationToken cancellationToken = default);

    [DELETE("/{id}")]
    Task DeleteAsync([PathParam] int id, CancellationToken cancellationToken = default);

    // A FilePart parameter makes the request multipart/form-data; the caption is another part.
    [POST("/{id}/photo")]
    Task<PhotoInfo> UploadPhotoAsync(
        [PathParam] int id,
        FilePart photo,
        [FormParam] string? caption = null,
        CancellationToken cancellationToken = default);

    // The body as an unread stream, for downloads. The caller disposes it.
    [GET("/{id}/photo")]
    Task<Stream> DownloadPhotoAsync([PathParam] int id, CancellationToken cancellationToken = default);

    // Items are yielded while the JSON array is still arriving.
    [GET("/export")]
    IAsyncEnumerable<Product> ExportAsync(CancellationToken cancellationToken = default);
}
