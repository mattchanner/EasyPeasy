# Query objects, timeouts and authentication

## Query objects

Search and list endpoints often take many optional filters. Rather than a long parameter list, put them on a class and
mark the parameter `[QueryObject]`:

```csharp
public sealed class CustomerFilter
{
    public string? Name { get; init; }
    public string[]? Tags { get; init; }
    public int PageSize { get; init; } = 50;

    [QueryParam("sort_by")]
    public string? SortBy { get; init; }
}

[GET("/customers")]
Task<List<Customer>> SearchAsync([QueryObject] CustomerFilter filter, CancellationToken cancellationToken = default);
```

```csharp
await customers.SearchAsync(new CustomerFilter { Name = "ann", Tags = ["vip", "uk"], SortBy = "name" });
// GET .../customers?name=ann&tags=vip&tags=uk&pageSize=50&sort_by=name
```

How properties are sent:

- Every public instance property with a public getter is sent, including inherited ones. Write-only, static and
  non-public properties are skipped.
- Names are camelCased the same way System.Text.Json does it: `PageSize` becomes `pageSize`, `URLValue` becomes
  `urlValue`. `[QueryParam("name")]` on a property sets the name.
- Values are [formatted like any other query parameter](defining-apis.md#how-values-are-formatted). `null` values are
  left out, and sequences repeat the key.
- A `null` object adds nothing. Structs and nullable structs work too.
- `[QueryObject]` can be combined with ordinary `[QueryParam]` parameters.

The generator reads the properties in compiled code, so there's no reflection involved and query objects work under
Native AOT. A type with no readable properties, such as `string` or `int`, is a build error
([EP0016](../diagnostics/ep0016.md)).

## Timeouts

`[Timeout]` limits how long a call may take, in seconds. On an interface it applies to every method, and a method's own
`[Timeout]` replaces it:

```csharp
[Timeout(10)]
public interface IReportApi
{
    [GET("/summary")]
    Task<Summary> SummaryAsync();                  // 10 seconds

    [POST("/build"), Timeout(120)]
    Task BuildAsync(ReportRequest request);        // 2 minutes

    [GET("/ping"), Timeout(0.5)]
    Task PingAsync();                              // 500 milliseconds
}
```

When the time runs out, the call throws `TaskCanceledException` whose `InnerException` is a `TimeoutException`. That's
exactly what `HttpClient` throws when its own `Timeout` elapses, so one `catch` handles both:

```csharp
try
{
    await reports.BuildAsync(request);
}
catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
{
    // Timed out.
}
```

If the caller's own `CancellationToken` cancels the call, that is reported as an ordinary cancellation, not a timeout.

What the timeout covers:

| Return type | The timeout covers |
|---|---|
| `Task`, `Task<T>`, `ApiResponse<T>` and the `ValueTask` forms | Sending the request and reading the whole response |
| `Task<Stream>`, `Task<HttpResponseMessage>` | Sending the request, until the response headers arrive |
| `IAsyncEnumerable<T>` | The whole enumeration, including time spent in your loop |

`HttpClient.Timeout` (100 seconds by default) still applies, so the shorter of the two wins. To allow a method more than
100 seconds, raise `HttpClient.Timeout` too:

```csharp
services.AddEasyPeasyClient<IReportApi>(new Uri("https://reports.example.com/"))
    .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromMinutes(5));
```

The timeout must be greater than zero ([EP0015](../diagnostics/ep0015.md)). For retries, per-attempt timeouts and
circuit breakers, use a resilience handler. See [Dependency injection and resilience](dependency-injection.md).

## Authentication

### Bearer tokens

Set `BearerTokenProvider` and every request gets an `Authorization: Bearer <token>` header:

```csharp
services.AddEasyPeasyClient<ICustomerApi>((provider, settings) =>
{
    var tokens = provider.GetRequiredService<ITokenCache>();
    settings.BearerTokenProvider = cancellationToken => tokens.GetAccessTokenAsync(cancellationToken);
})
.ConfigureHttpClient(client => client.BaseAddress = new Uri("https://api.example.com/v1/"));
```

Without dependency injection:

```csharp
var settings = new EasyPeasySettings
{
    BearerTokenProvider = async cancellationToken => await credential.GetTokenAsync(cancellationToken),
};
var customers = EasyPeasyClient.Create<ICustomerApi>("https://api.example.com/v1/", settings);
```

- The provider is called for every request, so it should cache tokens and refresh them when they expire. Libraries
  such as MSAL and Azure.Identity already do this.
- When it returns `null` or an empty string, no header is sent.
- A method that sets `Authorization` itself, with `[Header]` or `[HeaderParam("Authorization")]`, keeps its own value
  and the provider isn't called.
- The settings are created once per client type and then reused, so resolve singleton services in the provider, not
  scoped ones.

### Other schemes

For API keys, Basic authentication or request signing, use a `DelegatingHandler`. It sees every request before it is
sent, and works for any `HttpClient`:

```csharp
public sealed class ApiKeyHandler(IConfiguration configuration) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Add("X-Api-Key", configuration["Customers:ApiKey"]);
        return base.SendAsync(request, cancellationToken);
    }
}
```

```csharp
services.AddTransient<ApiKeyHandler>();
services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"))
    .AddHttpMessageHandler<ApiKeyHandler>();
```

A fixed key can also go straight on the interface, but then it is compiled into your code:

```csharp
[Header("X-Api-Key", "not-a-secret")]
public interface IPublicDataApi { ... }
```

Without dependency injection, put the handler in front of the `HttpClient`'s handler yourself:

```csharp
var http = new HttpClient(new ApiKeyHandler(configuration) { InnerHandler = new SocketsHttpHandler() })
{
    BaseAddress = new Uri("https://api.example.com/v1/"),
};
var customers = EasyPeasyClient.Create<ICustomerApi>(http);
```
