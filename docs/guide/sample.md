# The Greengrocer sample

The repository's [`examples`](https://github.com/mattchanner/EasyPeasy/tree/master/examples) folder holds a small shop: an ASP.NET Core minimal API, a console app that calls every endpoint through EasyPeasy, and a test project. Between them they use every kind of request and response EasyPeasy supports.

| Project | What it is |
| --- | --- |
| `Greengrocer.Contracts` | The models and the three EasyPeasy interfaces: `ICatalogApi`, `IOrdersApi` and `IShopApi`. The client is generated here, so anything that references it can call the API. |
| `Greengrocer.Api` | A minimal API with an in-memory store. It knows nothing about EasyPeasy. |
| `Greengrocer.Client` | A console app that registers the clients with dependency injection and takes a numbered tour of the API. |
| `Greengrocer.Tests` | Integration tests with `WebApplicationFactory`, and unit tests with a stub handler. |

## Run it

Start the API in one terminal:

```shell
dotnet run --project examples/Greengrocer.Api
```

It listens on `http://localhost:5080`. Then run the tour in another:

```shell
dotnet run --project examples/Greengrocer.Client
```

Each step prints the request it sent (in grey) and what came back:

```text
3. Search with a query object: each property becomes a query parameter
   GET /products/search?category=Vegetables&maxPrice=2.00&page=1&pageSize=10&sort_by=-price -> 200 OK
   2 match, page 1:
     Garden peas £1.20
     Chantenay carrots £0.95
```

To point the client at another address, pass `--Api:BaseAddress=https://localhost:7080/`.

## What the tour covers

| Step | Feature | Interface method |
| --- | --- | --- |
| Read one product | `[PathParam]` | `ICatalogApi.GetAsync` |
| Find products | `[QueryParam]`, with an array sent as `?tag=a&tag=b` | `ICatalogApi.FindAsync` |
| Search | `[QueryObject]` with a renamed property (`sort_by`) | `ICatalogApi.SearchAsync` |
| Create a product | JSON body; `ApiResponse<T>` for the `Location` header | `ICatalogApi.CreateAsync` |
| Validation errors | `ApiResponse<T>.Error` holding a problem details body | `ICatalogApi.CreateAsync` |
| Check for a product | `[HEAD]` returning `ApiResponse` for the `ETag` | `ICatalogApi.CheckAsync` |
| Update | `[HeaderParam("If-Match")]` for optimistic concurrency | `ICatalogApi.UpdateAsync` |
| Stale update | `ApiException` for 412 Precondition Failed | `ICatalogApi.UpdateAsync` |
| Change the price | `[FormParam]` and a `ValueTask<T>` result | `ICatalogApi.SetPriceAsync` |
| Upload a photo | `FilePart` and a caption, sent as `multipart/form-data` | `ICatalogApi.UploadPhotoAsync` |
| Download the photo | `Task<Stream>` | `ICatalogApi.DownloadPhotoAsync` |
| Delete | `Task`, then a 404 from `ApiResponse<T>` without an exception | `ICatalogApi.DeleteAsync` |
| Stream the catalogue | `IAsyncEnumerable<T>`, stopping early | `ICatalogApi.ExportAsync` |
| Place an order | `EasyPeasySettings.BearerTokenProvider` | `IOrdersApi.PlaceAsync` |
| Count products | A `text/plain` response read as an `int` | `IShopApi.ProductCountAsync` |
| A slow report | `[Timeout(1)]` | `IShopApi.SlowReportAsync` |
| A flaky endpoint | Retries from `AddStandardResilienceHandler` | `IShopApi.FlakyAsync` |
| Echo headers | `[Header]` on the interface and `[HeaderParam]` | `IShopApi.EchoHeadersAsync` |

## How the client is wired up

`Greengrocer.Client/Program.cs` registers each interface with [dependency injection](dependency-injection.md). Each registration is an ordinary `IHttpClientBuilder`, so handlers and resilience work as they do for any typed client:

```csharp
builder.Services.AddTransient<ConsoleLoggingHandler>();

builder.Services.AddEasyPeasyClient<ICatalogApi>(baseAddress)
    .AddHttpMessageHandler<ConsoleLoggingHandler>();

builder.Services.AddEasyPeasyClient<IOrdersApi>(baseAddress, settings =>
        settings.BearerTokenProvider = _ => ValueTask.FromResult<string?>("sample-token"))
    .AddHttpMessageHandler<ConsoleLoggingHandler>();

var shopClient = builder.Services.AddEasyPeasyClient<IShopApi>(baseAddress);
shopClient.AddStandardResilienceHandler(options => options.Retry.Delay = TimeSpan.FromMilliseconds(200));
shopClient.AddHttpMessageHandler<ConsoleLoggingHandler>();
```

The logging handler on `IShopApi` is added after the resilience handler, so it sits inside the retry loop and prints every attempt:

```text
17. A flaky endpoint: the resilience handler retries the 503s
   GET /flaky?id=1c92… -> 503 Service Unavailable
   GET /flaky?id=1c92… -> 503 Service Unavailable
   GET /flaky?id=1c92… -> 200 OK
   Succeeded on attempt 3
```

## The tests

`Greengrocer.Tests` shows both approaches from [Testing](testing.md):

- `ApiTests` hosts the API in memory with `WebApplicationFactory<Program>` and hands its `HttpClient` to `EasyPeasyClient.Create<T>()`. No ports, no network.
- `StubHandlerTests` uses a stub `HttpMessageHandler` to check the exact URL a method builds, and that `[Timeout]` gives up on time.

```shell
dotnet test examples/Greengrocer.Tests
```
