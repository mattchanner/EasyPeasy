---
_disableToc: true
---
# EasyPeasy documentation

EasyPeasy turns an annotated C# interface into a typed REST client. A source generator writes the `HttpClient` code while you build, so there's no reflection at run time, mistakes are build errors, and the result works with Native AOT.

```csharp
[Path("/customers")]
public interface ICustomerApi
{
    [GET("/{id}")]
    Task<Customer> GetAsync([PathParam] int id, CancellationToken cancellationToken = default);
}

var api = EasyPeasyClient.Create<ICustomerApi>("https://api.example.com/");
var customer = await api.GetAsync(42);
```

## Start here

- [Getting started](guide/getting-started.md): install the package and make your first call.
- [Defining an API](guide/defining-apis.md): HTTP methods, paths, query strings, headers, bodies, forms and uploads.
- [The Greengrocer sample](guide/sample.md): a minimal API and a client that exercises every feature.

## Go further

- [Query objects, timeouts and authentication](guide/query-timeouts-auth.md)
- [Responses and errors](guide/responses-and-errors.md): `ApiResponse<T>`, `ApiException` and streaming.
- [Serialization](guide/serialization.md): System.Text.Json source generation, XML, images and your own media types.
- [Native AOT and trimming](guide/native-aot.md)
- [Dependency injection and resilience](guide/dependency-injection.md): `IHttpClientFactory`, handlers and Polly.
- [Testing your clients](guide/testing.md)

## Reference

- [Diagnostics](diagnostics/index.md): every `EP` build error, what causes it and how to fix it.
- [API reference](api/index.md): the public types of every package.
- [Migrating from 2.x](guide/migrating-from-2x.md) and the [FAQ](guide/faq.md).
