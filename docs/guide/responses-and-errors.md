# Responses and errors

What a method returns decides how the response is read and how failures are reported.

## Return types

| Return type | What you get | On a 4xx or 5xx status |
|---|---|---|
| `Task`, `ValueTask` | Nothing; the call completes when the response arrives | Throws `ApiException` |
| `Task<T>`, `ValueTask<T>` | The body, deserialized as `T` | Throws `ApiException` |
| `Task<ApiResponse>` | The status code and headers | Returned in the result |
| `Task<ApiResponse<T>>` | The body as `T`, plus the status and headers | Returned in the result |
| `IAsyncEnumerable<T>` | Items from a JSON array, as they arrive | Throws `ApiException` when enumeration starts |
| `Task<byte[]>` | The raw body | Throws `ApiException` |
| `Task<Stream>` | The body as an unread stream | Throws `ApiException` |
| `Task<HttpResponseMessage>` | The raw response | Returned as is: no status check |

Any other return type, including a synchronous one, is a build error ([EP0005](../diagnostics/ep0005.md)).

## Reading the body

The body is read according to the response's own `Content-Type`. If the response has none, the method's
[`[Consumes]`](defining-apis.md#media-types) type is used, and then the default (`application/json`).

- `application/json` and any `+json` type, such as `application/problem+json`, are read with System.Text.Json.
- `text/*` types are read as text and converted to the requested type, so a `text/plain` body of `42` can be read as
  an `int`. Numbers, `bool`, `Guid`, dates and enums are supported.
- A `204 No Content` response, an empty body, or a `HEAD` request gives `default(T)`: `null` for classes, `0` for `int`.
  Declare the result nullable (`Task<Customer?>`) if the endpoint can answer with no content.

## Exceptions

`ApiException` is thrown for any status code outside the 2xx range. It derives from `HttpRequestException`, so existing
handlers for that type still catch it, and it keeps what you need to understand the failure:

| Property | Contains |
|---|---|
| `StatusCode` | The response status code |
| `ReasonPhrase` | The reason phrase, such as `Not Found` |
| `Content` | The response body as text, so error details from the server aren't lost |
| `Headers`, `ContentHeaders` | The response headers |
| `Method`, `RequestUri` | The request that failed |

```csharp
try
{
    await customers.CreateAsync(customer);
}
catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
{
    logger.LogWarning("Customer already exists: {Details}", ex.Content);
}
```

To read a structured error body such as RFC 9457 problem details, deserialize `ex.Content`:

```csharp
catch (ApiException ex) when (ex.HasContent)
{
    var problem = JsonSerializer.Deserialize<ProblemDetails>(ex.Content!, JsonSerializerOptions.Web);
}
```

Network failures, DNS errors and timeouts aren't wrapped. They surface as the `HttpRequestException` or
`TaskCanceledException` that `HttpClient` throws, even for methods that return `ApiResponse`.

## Checking the status instead of catching

When a 404 or 409 is an expected answer rather than a failure, return `ApiResponse<T>`. It never throws for a status
code:

```csharp
[GET("/{id}")]
Task<ApiResponse<Customer>> TryGetAsync([PathParam] int id);
```

```csharp
var response = await customers.TryGetAsync(id);
if (response.IsSuccessStatusCode)
{
    Customer customer = response.Content!;
}
else if (response.StatusCode == HttpStatusCode.NotFound)
{
    // No such customer.
}
else
{
    throw response.Error;   // the ApiException, with the body
}
```

`ApiResponse` (without a type) does the same for endpoints with no body to read. Both also give you the response
`Headers`, which is the way to read headers such as `ETag` or `Location` alongside the content. To throw after all,
call `response.EnsureSuccessStatusCode()`.

## Streaming large responses

### Item by item

Return `IAsyncEnumerable<T>` to read a JSON array while it downloads. Each item is available as soon as it has been
read, so memory use stays flat however long the array is:

```csharp
[GET("/export")]
IAsyncEnumerable<Customer> ExportAsync(CancellationToken cancellationToken = default);
```

```csharp
await foreach (var customer in customers.ExportAsync(cancellationToken))
{
    await writer.WriteAsync(customer);
}
```

The request is sent when the enumeration starts, not when the method is called. Breaking out of the loop stops the
download.

### Raw bytes

`Task<Stream>` gives you the body without reading it, for downloads you want to copy straight to a file:

```csharp
[GET("/{id}/photo")]
Task<Stream> DownloadPhotoAsync([PathParam] int id);
```

```csharp
await using var photo = await customers.DownloadPhotoAsync(42);
await using var file = File.Create("photo.jpg");
await photo.CopyToAsync(file);
```

> [!IMPORTANT]
> Dispose the stream when you've finished with it. It holds the connection open until you do.

`Task<byte[]>` reads the whole body into memory, which is simpler for small files.

### The whole response

`Task<HttpResponseMessage>` returns the response exactly as `HttpClient` gave it: no status check, nothing read. Use it
for unusual cases, such as reading trailing headers. Dispose it when you're done.
