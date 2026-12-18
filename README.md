EasyPeasy
=========

[![CI](https://github.com/mattchanner/EasyPeasy/actions/workflows/ci.yml/badge.svg)](https://github.com/mattchanner/EasyPeasy/actions/workflows/ci.yml)
[![Docs](https://img.shields.io/badge/docs-mattchanner.github.io-72c944)](https://mattchanner.github.io/EasyPeasy/docs/)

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
dotnet add package EasyPeasy.Client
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

## Documentation

The full documentation is at **[mattchanner.github.io/EasyPeasy/docs](https://mattchanner.github.io/EasyPeasy/docs/)**:

- [Getting started](https://mattchanner.github.io/EasyPeasy/docs/guide/getting-started.html)
- [Defining an API](https://mattchanner.github.io/EasyPeasy/docs/guide/defining-apis.html): HTTP methods, paths, query strings, headers, bodies, forms and uploads
- [Query objects, timeouts and authentication](https://mattchanner.github.io/EasyPeasy/docs/guide/query-timeouts-auth.html)
- [Responses and errors](https://mattchanner.github.io/EasyPeasy/docs/guide/responses-and-errors.html): `ApiResponse<T>`, `ApiException` and streaming
- [Serialization](https://mattchanner.github.io/EasyPeasy/docs/guide/serialization.html) and [Native AOT](https://mattchanner.github.io/EasyPeasy/docs/guide/native-aot.html)
- [Dependency injection and resilience](https://mattchanner.github.io/EasyPeasy/docs/guide/dependency-injection.html)
- [Testing your clients](https://mattchanner.github.io/EasyPeasy/docs/guide/testing.html)
- [The Greengrocer sample](https://mattchanner.github.io/EasyPeasy/docs/guide/sample.html): a minimal API and a client that uses every feature
- [Diagnostics](https://mattchanner.github.io/EasyPeasy/docs/diagnostics/): every `EP` build error and how to fix it
- [Migrating from 2.x](https://mattchanner.github.io/EasyPeasy/docs/guide/migrating-from-2x.html) and the [FAQ](https://mattchanner.github.io/EasyPeasy/docs/guide/faq.html)
- [API reference](https://mattchanner.github.io/EasyPeasy/docs/api/)

## Building

```
dotnet test
dotnet pack -c Release -o packages
```

The `examples` folder holds the Greengrocer sample. Run `dotnet run --project examples/Greengrocer.Api`, then
`dotnet run --project examples/Greengrocer.Client` in another terminal.

The documentation is built with [DocFX](https://dotnet.github.io/docfx/) from the `docs` folder. To preview it:

```
dotnet tool restore
dotnet docfx docs/docfx.json --serve
```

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
