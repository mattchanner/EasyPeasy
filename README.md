EasyPeasy
=========

[![CI](https://github.com/mattchanner/EasyPeasy/actions/workflows/ci.yml/badge.svg)](https://github.com/mattchanner/EasyPeasy/actions/workflows/ci.yml)

EasyPeasy gets rid of the boilerplate needed to call REST APIs. Describe the API as a C# interface,
annotate it with [JAX-RS](http://en.wikipedia.org/wiki/Java_API_for_RESTful_Web_Services) style attributes,
and EasyPeasy generates an `HttpClient`-based implementation at compile time.

- **Compile-time generation.** A Roslyn source generator writes the client, so mistakes such as a
  `{variable}` with no matching parameter are build errors. The code is plain C# you can step into.
- **Native AOT and trimming.** No reflection or runtime code generation. Pair it with a
  `JsonSerializerContext` and the client publishes with `PublishAot`.
- **Built on `HttpClient`.** Works with `IHttpClientFactory`, `DelegatingHandler`s, resilience handlers and
  OpenTelemetry, because it is an ordinary `HttpClient`.
- **Modern .NET.** System.Text.Json, `CancellationToken`, `ValueTask`, `IAsyncEnumerable<T>` streaming,
  multipart uploads, and nullable annotations.

## Installation

```
dotnet add package EasyPeasy
dotnet add package EasyPeasy.Extensions.DependencyInjection   # for IHttpClientFactory
```

Optional add-ons: `EasyPeasy.Xml` (DataContractSerializer XML) and `EasyPeasy.SkiaSharp` (image bodies).

## Example

```csharp
using EasyPeasy;
using EasyPeasy.Attributes;

public sealed record Customer(int Id, string Name);

[Path("/customers")]
public interface ICustomerApi
{
    [GET("/{id}")]
    Task<Customer> GetAsync([PathParam] int id, CancellationToken cancellationToken = default);

    [GET]
    Task<List<Customer>> SearchAsync([QueryParam] string? name = null, [QueryParam("tag")] string[]? tags = null);

    // A parameter without a binding attribute is the request body (JSON by default).
    [POST]
    Task<Customer> CreateAsync(Customer customer);

    [PATCH("/{id}")]
    Task RenameAsync([PathParam] int id, [FormParam] string name);

    [DELETE("/{id}")]
    Task DeleteAsync([PathParam] int id, [HeaderParam("If-Match")] string? etag = null);

    // Report 4xx/5xx through the result rather than throwing.
    [GET("/{id}")]
    Task<ApiResponse<Customer>> TryGetAsync([PathParam] int id);

    // Items are yielded while the JSON array is still arriving.
    [GET("/export")]
    IAsyncEnumerable<Customer> ExportAsync(CancellationToken cancellationToken = default);

    // FileInfo and FilePart parameters make the request multipart/form-data.
    [POST("/{id}/documents")]
    Task UploadAsync([PathParam] int id, FilePart document, [FormParam] string? description = null);
}
```

### With dependency injection

```csharp
builder.Services
    .AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"))
    .AddHttpMessageHandler<AuthHandler>()          // any DelegatingHandler
    .AddStandardResilienceHandler();               // Microsoft.Extensions.Http.Resilience

// Inject ICustomerApi anywhere:
public sealed class CustomerService(ICustomerApi customers) { ... }
```

### Without dependency injection

```csharp
// Uses a shared, pooled HttpClient.
var customers = EasyPeasyClient.Create<ICustomerApi>("https://api.example.com/v1/");

// Or bring your own HttpClient (EasyPeasy does not dispose it).
var customers = EasyPeasyClient.Create<ICustomerApi>(httpClient);
```

## How requests are built

| Attribute | Applies to | Effect |
|---|---|---|
| `[GET]`, `[POST]`, `[PUT]`, `[PATCH]`, `[DELETE]`, `[HEAD]`, `[OPTIONS]` | method | HTTP method, with an optional path: `[GET("/{id}")]` |
| `[Path("/x")]` | interface, method | Path. Interface path, then method path, are appended to the base address, **including any path in the base address** |
| `[PathParam]` | parameter | Fills a `{name}` in the path. Values are escaped, so `a/../b` stays one segment |
| `[QueryParam]` | parameter | Query string value. `null` is left out; arrays and lists repeat the key |
| `[QueryObject]` | parameter | Each public readable property becomes a query parameter, camelCased (`PageSize` → `pageSize`); `[QueryParam("name")]` on a property renames it. A `null` object adds nothing |
| `[HeaderParam("X")]` | parameter | Request header. `null` is left out. `Content-Type` and other content headers apply to the body |
| `[FormParam]` | parameter | `application/x-www-form-urlencoded` field, or a multipart part |
| `[Body]` | parameter | Explicitly marks the body (optional: an unannotated parameter is the body) |
| `[Header("X", "v")]` | interface, method | Fixed header. Method headers replace interface headers; `[HeaderParam]` replaces both |
| `[Multipart]` | method | Send `[FormParam]`s as `multipart/form-data` (automatic when a parameter is `FileInfo` or `FilePart`) |
| `[Consumes("type")]` | interface, method | `Accept` header; also picks the reader when a response has no `Content-Type` |
| `[Produces("type")]` | interface, method | Body serializer and `Content-Type` |
| `[Timeout(seconds)]` | interface, method | Time limit for the call (see below). A method's timeout replaces its interface's |

A `CancellationToken` parameter is passed to `HttpClient.SendAsync`. The parameter name is used when a binding
attribute has no name. Values are formatted with the invariant culture: `true`/`false`, ISO 8601 dates, enum names.
Replace `EasyPeasySettings.UrlParameterFormatter` to change this.

A query string in the base address (`https://api.example.com/v1/?api-key=abc`) is kept, and parameters are added after it.

`Stream`, `FilePart` and `FileInfo` bodies are disposed with the request once it has been sent, so pass a stream
you don't need afterwards.

### Query objects

```csharp
public sealed class CustomerFilter
{
    public string? Name { get; init; }
    public int PageSize { get; init; } = 50;
    [QueryParam("sort_by")] public string? SortBy { get; init; }
}

[GET("/customers")]
Task<List<Customer>> SearchAsync([QueryObject] CustomerFilter filter);
// GET /customers?name=Ann&pageSize=50&sort_by=name
```

The generator reads the properties directly, so there is no reflection and it works under Native AOT.

### Timeouts

```csharp
[Timeout(10)]                      // every method: 10 seconds
public interface IReportApi
{
    [GET("/summary")] Task<Summary> SummaryAsync();
    [POST("/build"), Timeout(120)] Task BuildAsync();   // this method: 2 minutes
}
```

The timeout covers sending the request and reading the response; for `IAsyncEnumerable<T>` it covers the whole
enumeration, and for `Stream` and `HttpResponseMessage` results it ends when the headers arrive. When it elapses the call
throws `TaskCanceledException` with an inner `TimeoutException`, just as `HttpClient.Timeout` does. `HttpClient.Timeout`
(100 seconds by default) still applies, so the shorter one wins. For retries and circuit breakers, use
`AddStandardResilienceHandler()`.

### Bearer tokens

```csharp
services.AddEasyPeasyClient<ICustomerApi>((provider, settings) =>
{
    var tokens = provider.GetRequiredService<ITokenCache>();
    settings.BearerTokenProvider = cancellationToken => tokens.GetAccessTokenAsync(cancellationToken);
}).ConfigureHttpClient(c => c.BaseAddress = new Uri("https://api.example.com/v1/"));
```

The provider is called for every request and its token is sent as `Authorization: Bearer <token>`, so cache tokens in
the provider. No header is added when it returns `null` or an empty string, or when the method already sets
`Authorization` with `[Header]` or `[HeaderParam]`. For other schemes, add a `DelegatingHandler`.

## Return types

| Return type | Behaviour |
|---|---|
| `Task`, `ValueTask` | Throws `ApiException` for a non-2xx status |
| `Task<T>`, `ValueTask<T>` | Deserializes the body using the **response's** `Content-Type` (falling back to `[Consumes]`). `204 No Content` gives `default` |
| `Task<ApiResponse>`, `Task<ApiResponse<T>>` | Never throws for status codes; check `IsSuccessStatusCode`, `Content`, `Error`, `Headers` |
| `IAsyncEnumerable<T>` | Streams a JSON array item by item |
| `Task<byte[]>` | The raw body |
| `Task<Stream>` | The unread body stream. Dispose it |
| `Task<HttpResponseMessage>` | The raw response, with no status check. Dispose it |

`ApiException` derives from `HttpRequestException` and carries `StatusCode`, `Content` (the body text), `Headers`,
`Method` and `RequestUri`. Network failures and timeouts are not wrapped: they surface as the `HttpRequestException` or
`TaskCanceledException` that `HttpClient` throws, even for `ApiResponse` methods.

## Serialization

JSON uses System.Text.Json with `JsonSerializerDefaults.Web` (camelCase, case-insensitive). Clients created without
custom options share one read-only `JsonSerializerOptions`, and with it System.Text.Json's metadata cache, so creating
many clients stays cheap. To customize JSON, pass your own options as shown below. `text/*` bodies are read as
strings and converted to primitives, so `text/plain` `42` can be read as an `int`. `+json` and `+xml` media types
use the JSON and XML handlers.

```csharp
var settings = new EasyPeasySettings
{
    // Custom JSON options, or a JsonSerializerContext for trimming and Native AOT:
    MediaTypeHandlers = MediaTypeHandlerRegistry.CreateDefault(
        new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJsonContext.Default }),
};

settings.MediaTypeHandlers.AddXml();              // EasyPeasy.Xml
settings.MediaTypeHandlers.AddSkiaSharpImages();  // EasyPeasy.SkiaSharp
settings.MediaTypeHandlers.Register("application/x-msgpack", new MyMessagePackHandler());  // any IMediaTypeHandler

services.AddEasyPeasyClient<ICustomerApi>(s => s.MediaTypeHandlers = settings.MediaTypeHandlers);
```

## Compile-time diagnostics

| Id | Problem |
|---|---|
| EP0001 | Method has no HTTP method attribute |
| EP0002 | Interface declares a property or event |
| EP0003 / EP0004 | Generic method / generic interface |
| EP0005 | Return type isn't `Task`, `Task<T>`, `ValueTask`, `ValueTask<T>` or `IAsyncEnumerable<T>` |
| EP0006 | `ref`, `out` or `in` parameter |
| EP0007 / EP0008 | More than one body / body combined with form fields |
| EP0009 / EP0010 | `{variable}` with no `[PathParam]` / `[PathParam]` not in the path |
| EP0011 | Parameter has more than one binding attribute |
| EP0012 | Interface is private or protected |
| EP0013 / EP0014 | More than one HTTP method attribute / `CancellationToken` |
| EP0015 | `[Timeout]` is zero, negative or too large |
| EP0016 | `[QueryObject]` type has no public readable properties |

## Upgrading from 2.x

3.0 replaces the Reflection.Emit runtime with a source generator, and custom plumbing with standard `HttpClient`
features.

| 2.x | 3.0 |
|---|---|
| `new EasyPeasyFactory().Create<T>(uri)` | `EasyPeasyClient.Create<T>(uri)` or `services.AddEasyPeasyClient<T>(uri)` |
| `ICredentials` argument (was ignored) | `HttpClientHandler.Credentials`, or a `DelegatingHandler` that sets `Authorization` |
| `IRequestInterceptor`, `BeforeSend`/`ResponseReceived` events | A `DelegatingHandler` |
| `IServiceClient.Timeout` | `HttpClient.Timeout`, or `AddStandardResilienceHandler()` |
| `HttpRequestException` from `EnsureSuccessStatusCode` | `ApiException` (still an `HttpRequestException`) with status and body |
| `Task<IHttpResponse>` | `Task<HttpResponseMessage>` or `Task<ApiResponse<T>>` |
| Newtonsoft.Json, PascalCase bodies | System.Text.Json, camelCase bodies (pass `JsonSerializerOptions` to change) |
| Default media type `text/xml` | `application/json`. Add `EasyPeasy.Xml` and `[Consumes]`/`[Produces]` for XML |
| `IMediaTypeHandler.ReadObject`/`WriteObject` (sync) | `DeserializeAsync`/`Serialize` over `HttpContent` |
| Images via SkiaSharp in the core package | `byte[]`/`Stream` in core, or the `EasyPeasy.SkiaSharp` add-on |
| MEF `[Export]` | Dependency injection |
| `[PathParam("name")]` required | `[PathParam]` uses the parameter name; `[GET("/path")]` shorthand |
| `Task<int>` read as raw binary | Read with the response media type (`42` in JSON or text) |

Bugs fixed in 3.0: the base address path was dropped; interfaces with the same name in different namespaces
collided; path parameters could add path segments; inherited interface methods failed with `TypeLoadException`;
multipart uploads lost their boundary; network failures skipped interceptors; each client created its own
`HttpClient` and never disposed responses.

## Building

```
dotnet test
dotnet pack -c Release -o packages
```

The `examples` folder has a small ASP.NET Core server and a client that uses it. Run
`dotnet run --project examples/EasyPeasy.Example.Server`, then `dotnet run --project examples/EasyPeasy.Example`.

Public API changes fail the build until they are recorded in the project's `PublicAPI.Unshipped.txt` (the IDE code fix
for RS0016 adds them, or run `dotnet format analyzers --diagnostics RS0016`).

### Releasing

Push a tag such as `v3.0.1`. CI packs that version (the tag is the version, not `Directory.Build.props`) and pushes it
to NuGet with [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing). This needs a
trusted publishing policy on nuget.org for this repository's `ci.yml`, created by the nuget.org account named in the
workflow's `NuGet/login` step. After a release:

- Move the entries in each `PublicAPI.Unshipped.txt` into `PublicAPI.Shipped.txt`, and the rules in
  `AnalyzerReleases.Unshipped.md` into a new section of `AnalyzerReleases.Shipped.md`.
- Set `PackageValidationBaselineVersion` in `Directory.Build.props` to the released version.
- Bump `<Version>` in `Directory.Build.props`, which only sets the version of local and untagged CI builds.

## License

[MIT](LICENSE)
