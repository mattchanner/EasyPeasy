# Dependency injection and resilience

`EasyPeasy.Extensions.DependencyInjection` registers clients with `IHttpClientFactory`, the standard way to use
`HttpClient` in ASP.NET Core and hosted apps.

```shell
dotnet add package EasyPeasy.Extensions.DependencyInjection
```

## Registering a client

```csharp
builder.Services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"));
```

`ICustomerApi` is registered as a transient service backed by a typed `HttpClient`. The factory pools the underlying
connections and recycles them periodically, so you get efficient connection reuse without stale DNS entries.
Inject it into transient or scoped services. A singleton would keep one `HttpClient` for ever and miss those refreshes; inject `IServiceProvider` or a factory there instead.

`AddEasyPeasyClient` returns the usual `IHttpClientBuilder`, so everything you can do with an `HttpClient` registration
works here.

### Base address from configuration

```csharp
builder.Services.AddEasyPeasyClient<ICustomerApi>()
    .ConfigureHttpClient((services, client) =>
    {
        var options = services.GetRequiredService<IOptions<CustomerApiOptions>>().Value;
        client.BaseAddress = options.BaseAddress;
    });
```

### Settings

Pass a delegate to configure the client's `EasyPeasySettings`. The overload that receives the `IServiceProvider` can use
other services:

```csharp
builder.Services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"), settings =>
{
    settings.MediaTypeHandlers = MediaTypeHandlerRegistry.CreateDefault(jsonOptions);
});

builder.Services.AddEasyPeasyClient<ICustomerApi>((services, settings) =>
{
    var tokens = services.GetRequiredService<ITokenCache>();
    settings.BearerTokenProvider = tokens.GetAccessTokenAsync;
});
```

Settings are built once per client type and reused for every instance, so resolve singleton services here.

## Handlers

A `DelegatingHandler` sees every request and response. Use one for logging, headers, authentication schemes or
anything else that applies to every call:

```csharp
public sealed class CorrelationHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (accessor.HttpContext?.TraceIdentifier is { } id)
        {
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", id);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
```

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<CorrelationHandler>();
builder.Services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"))
    .AddHttpMessageHandler<CorrelationHandler>();
```

Handlers run in the order they're added: the first one added is the outermost, and sees the request first and the
response last.

## Resilience

[Microsoft.Extensions.Http.Resilience](https://learn.microsoft.com/dotnet/core/resilience/http-resilience) adds retries,
timeouts and circuit breakers as a handler:

```shell
dotnet add package Microsoft.Extensions.Http.Resilience
```

```csharp
builder.Services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"))
    .AddStandardResilienceHandler();
```

The standard handler retries transient failures (network errors, 408, 429 and 5xx responses) with exponential backoff,
limits the time for each attempt and for the whole operation, and opens a circuit breaker when a service keeps failing.
Its options can be tuned:

```csharp
    .AddStandardResilienceHandler(options =>
    {
        options.Retry.MaxRetryAttempts = 5;
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(60);
    });
```

Because retries happen inside the handler, an EasyPeasy method sees only the final outcome: the successful response, or
the `ApiException` for the last failed attempt.

> [!TIP]
> Handlers added after the resilience handler run once per attempt; handlers added before it run once per call. Add an
> authentication handler after it if each retry should get a fresh token.

If you use resilience timeouts, you usually don't need [`[Timeout]`](query-timeouts-auth.md#timeouts) as well.
`[Timeout]` suits clients that don't use the resilience package, or a single slow method that needs a different limit.

## Telemetry

EasyPeasy clients send requests through `HttpClient`, so the standard instrumentation applies with no extra setup. With
OpenTelemetry:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddHttpClientInstrumentation())
    .WithMetrics(metrics => metrics.AddHttpClientInstrumentation());
```

Each call becomes an HTTP client span carrying the method, URL and status code, and `IHttpClientFactory` logs each
request through `ILogger` under the `System.Net.Http.HttpClient.<name>` categories.

## More than one instance of the same interface

`AddEasyPeasyClient<T>` registers one client per interface. When you need the same API at several addresses, such as
regional deployments, register named `HttpClient`s and create the clients from them:

```csharp
builder.Services.AddHttpClient("customers-eu", c => c.BaseAddress = new Uri("https://eu.example.com/v1/"));
builder.Services.AddHttpClient("customers-us", c => c.BaseAddress = new Uri("https://us.example.com/v1/"));

builder.Services.AddKeyedTransient<ICustomerApi>("eu", (services, _) =>
    EasyPeasyClient.Create<ICustomerApi>(services.GetRequiredService<IHttpClientFactory>().CreateClient("customers-eu")));
builder.Services.AddKeyedTransient<ICustomerApi>("us", (services, _) =>
    EasyPeasyClient.Create<ICustomerApi>(services.GetRequiredService<IHttpClientFactory>().CreateClient("customers-us")));
```

```csharp
public sealed class Replicator([FromKeyedServices("eu")] ICustomerApi eu, [FromKeyedServices("us")] ICustomerApi us) { ... }
```
