# FAQ

## How is this different from Refit?

Both libraries turn an annotated interface into a client, and both are good choices. The differences:

- **No reflection at runtime.** EasyPeasy's generator writes all the request-building code at build time, and its CI
  publishes a client with Native AOT and fails on any trimming or AOT warning.
- **Mistakes are build errors.** A path variable with no parameter, two bodies, or an unsupported return type stops the
  build with an [`EP` diagnostic](../diagnostics/index.md) rather than failing at runtime.
- **JAX-RS style attributes.** `[GET]`, `[Path]`, `[PathParam]`, `[QueryParam]`, `[Consumes]` and `[Produces]` will be
  familiar if you've used JAX-RS or MicroProfile REST Client.

If Refit already works well for you, there's no pressing reason to switch.

## Can I see the generated code?

Yes. In Visual Studio, expand **Dependencies > Analyzers > EasyPeasy.SourceGenerator** in Solution Explorer. In Rider,
look under the project's **Generated** files. You can also write it to disk:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
</PropertyGroup>
```

It appears under `obj/<configuration>/<framework>/generated/`. You can set breakpoints in it and step through it.

## Why does `EasyPeasyClient.Create` say no client was generated?

The interface has no method with an HTTP method attribute, or the generator reported an error for it and skipped it.
Check the build output for `EP` diagnostics. The interface also has to be in a project that references the
`EasyPeasy.Client` package: the generator only sees interfaces in the project it runs in.

## How do I download a file?

Return `Task<Stream>` and copy it, which streams without holding the file in memory:

```csharp
[GET("/reports/{id}.pdf"), Consumes("application/pdf")]
Task<Stream> DownloadReportAsync([PathParam] int id);

await using var report = await api.DownloadReportAsync(7);
await using var file = File.Create("report.pdf");
await report.CopyToAsync(file);
```

See [streaming large responses](responses-and-errors.md#streaming-large-responses).

## How do I set a header for just one call?

Add a `[HeaderParam]` parameter, with a `null` default so callers can leave it out:

```csharp
[GET("/{id}")]
Task<Customer> GetAsync([PathParam] int id, [HeaderParam("X-Request-Id")] string? requestId = null);
```

For a header on every call, use `[Header]` or a [`DelegatingHandler`](dependency-injection.md#handlers).

## How do I read response headers?

Return `ApiResponse<T>`, which has the content and the `Headers`:

```csharp
[POST]
Task<ApiResponse<Customer>> CreateAsync(Customer customer);

var response = await customers.CreateAsync(customer);
var location = response.Headers.Location;
```

## How do I page through results?

Use a [query object](query-timeouts-auth.md#query-objects) for the paging parameters, and wrap the calls in an
`IAsyncEnumerable<T>` of your own:

```csharp
public static async IAsyncEnumerable<Customer> AllAsync(this ICustomerApi api, [EnumeratorCancellation] CancellationToken ct = default)
{
    for (int page = 1; ; page++)
    {
        var batch = await api.SearchAsync(new CustomerFilter { Page = page, PageSize = 100 }, ct);
        foreach (var customer in batch)
        {
            yield return customer;
        }

        if (batch.Count < 100)
        {
            yield break;
        }
    }
}
```

## Can I use it in Blazor WebAssembly, MAUI or a console app?

Yes. Anything that runs .NET 10 and has an `HttpClient` works. In Blazor WebAssembly, use the `HttpClient` registered
by the template, or `AddEasyPeasyClient`, so requests go through the browser's `fetch`.

## Does it support .NET Framework or older .NET versions?

No. EasyPeasy 3 targets .NET 10. The 0.2 releases of the old `EasyPeasy` package on NuGet support .NET Framework, but are no longer maintained.

## Why is the package called `EasyPeasy.Client`?

The `EasyPeasy` package ID on nuget.org belongs to an account that can no longer publish, so EasyPeasy 3 is published
as `EasyPeasy.Client`. Only the package ID changed: the assembly is still `EasyPeasy.dll`, and the namespaces are
still `EasyPeasy` and `EasyPeasy.Attributes`. The add-on packages keep their names. Use version 3.0.1 or later of the add-ons: their 3.0.0 versions depend
on an `EasyPeasy` 3.0.0 package that was never published.

## Is it thread-safe?

Yes. A client can be called from many threads at once, as `HttpClient` can. Each call builds its own request.

## Where do I report a bug or ask for a feature?

[Open an issue on GitHub](https://github.com/mattchanner/EasyPeasy/issues).
