# Migrating from 2.x

EasyPeasy 3.0 is a rewrite. Clients used to be built at runtime with Reflection.Emit; now a source generator writes
them while you build, and the custom plumbing of 2.x (interceptors, credentials, timeouts) is replaced by standard
`HttpClient` features. Your interfaces mostly keep working, but the code that creates and configures clients changes.

## Step by step

1. **Change the package.** 3.x is published as `EasyPeasy.Client`: remove the `EasyPeasy` package reference, add
   `EasyPeasy.Client`, and target .NET 10. Namespaces are unchanged (`EasyPeasy` and `EasyPeasy.Attributes`).
2. **Build.** Problems in your interfaces now show up as build errors with an `EP` code, each linked to a page that
   explains the fix. The most common one after upgrading is [EP0005](../diagnostics/ep0005.md), for synchronous
   methods.
3. **Make every method asynchronous.** Synchronous methods aren't supported, because they block a thread while waiting
   for the network:

   ```csharp
   // 2.x
   [GET, Path("/{name}")]
   Customer GetCustomer([PathParam("name")] string name);

   // 3.0
   [GET("/{name}")]
   Task<Customer> GetCustomerAsync([PathParam] string name, CancellationToken cancellationToken = default);
   ```

4. **Replace the factory** with dependency injection or `EasyPeasyClient.Create`:

   ```csharp
   // 2.x
   IEasyPeasyFactory factory = new EasyPeasyFactory();
   ICustomerService client = factory.Create<ICustomerService>(new Uri("http://server.com"));

   // 3.0, with dependency injection
   builder.Services.AddEasyPeasyClient<ICustomerService>(new Uri("http://server.com"));

   // 3.0, without
   ICustomerService client = EasyPeasyClient.Create<ICustomerService>("http://server.com");
   ```

5. **Move interceptors into a `DelegatingHandler`.** See the [example below](#interceptors).
6. **Check your JSON.** Bodies are now camelCase by default (see [below](#json-is-camelcase)).
7. **Update error handling** to catch `ApiException`, which now has the status code and response body.

## What changed

| 2.x | 3.0 |
|---|---|
| `new EasyPeasyFactory().Create<T>(uri)` | `services.AddEasyPeasyClient<T>(uri)` or `EasyPeasyClient.Create<T>(uri)` |
| MEF `[Export]` of the factory | Dependency injection |
| Synchronous methods (`Customer Get()`, `void Delete()`) | `Task<Customer>`, `Task`, or the `ValueTask` forms |
| `[GET, Path("/x")]` | Still works; `[GET("/x")]` is shorter |
| `[PathParam("name")]` required | `[PathParam]` uses the parameter name; give a name only when it differs |
| `IRequestInterceptor`, `BeforeSend`/`ResponseReceived` events | A `DelegatingHandler` |
| `ICredentials` argument (it was ignored) | `HttpClientHandler.Credentials`, `BearerTokenProvider`, or a `DelegatingHandler` |
| `IServiceClient.Timeout` | `[Timeout]`, `HttpClient.Timeout`, or `AddStandardResilienceHandler()` |
| `HttpRequestException` from `EnsureSuccessStatusCode` | `ApiException`, which is still an `HttpRequestException`, with the status code and body |
| `Task<IHttpResponse>` | `Task<ApiResponse<T>>`, or `Task<HttpResponseMessage>` for the raw response |
| Newtonsoft.Json with PascalCase bodies | System.Text.Json with camelCase bodies |
| Default media type `text/xml` | `application/json`. For XML, add `EasyPeasy.Xml` |
| `IMediaTypeHandler.ReadObject`/`WriteObject` | `DeserializeAsync`/`Serialize`, asynchronous and over `HttpContent` |
| Images through SkiaSharp in the core package | `byte[]` or `Stream` in the core package, or the `EasyPeasy.SkiaSharp` add-on |
| `Task<int>` read as raw binary | Read according to the response's media type (`42` as JSON or text) |

## Interceptors

A 2.x request interceptor:

```csharp
public class LoggingInterceptor : IRequestInterceptor
{
    public void OnBeforeSend(IHttpRequest request) => Console.WriteLine($"Sending {request.RequestUri}");
    public void OnReceive(IHttpResponse response) => Console.WriteLine("Response received");
}
```

becomes a `DelegatingHandler`, which also sees the response and any network failure:

```csharp
public sealed class LoggingHandler(ILogger<LoggingHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        logger.LogInformation("{Method} {Uri}: {Status}", request.Method, request.RequestUri, (int)response.StatusCode);
        return response;
    }
}

services.AddTransient<LoggingHandler>();
services.AddEasyPeasyClient<ICustomerService>(baseAddress).AddHttpMessageHandler<LoggingHandler>();
```

## JSON is camelCase

2.x sent `{"Id":1,"Name":"Ann"}`; 3.0 sends `{"id":1,"name":"Ann"}`. Reading is case-insensitive either way, so only
requests are affected. Most servers accept both. If yours needs PascalCase, keep the old naming:

```csharp
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNamingPolicy = null };
services.AddEasyPeasyClient<ICustomerService>(baseAddress, settings =>
    settings.MediaTypeHandlers = MediaTypeHandlerRegistry.CreateDefault(json));
```

Newtonsoft.Json attributes such as `[JsonProperty]` aren't read by System.Text.Json. Replace them with
`[JsonPropertyName]`, or register a [handler](serialization.md#writing-your-own-handler) that uses Newtonsoft.Json.

## XML services

2.x defaulted to XML. If your service still speaks XML, add the XML package and mark the interface:

```csharp
services.AddEasyPeasyClient<ICustomerService>(baseAddress, settings => settings.MediaTypeHandlers.AddXml());

[Consumes(MediaType.ApplicationXml), Produces(MediaType.ApplicationXml)]
public interface ICustomerService { ... }
```

## Bugs fixed in 3.0

- A path in the base address (`http://server/api/`) was dropped.
- Interfaces with the same name in different namespaces collided.
- Path parameters could add path segments (`a/../b`).
- Methods inherited from another interface failed with `TypeLoadException`.
- Multipart uploads lost their boundary.
- Network failures skipped interceptors.
- Each client created its own `HttpClient` and never disposed responses.
