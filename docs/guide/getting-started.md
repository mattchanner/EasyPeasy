# Getting started

EasyPeasy turns a C# interface into a REST client. You describe each endpoint as a method, add attributes that say how
its parameters map onto the request, and a source generator writes the `HttpClient` code while you build.

## Install

```shell
dotnet add package EasyPeasy.Client
```

If your app uses dependency injection (ASP.NET Core, worker services, or anything with `IServiceCollection`), add the
integration package as well:

```shell
dotnet add package EasyPeasy.Extensions.DependencyInjection
```

EasyPeasy targets .NET 10. The source generator ships inside the `EasyPeasy.Client` package, so there is nothing else to
install or configure.

## Describe the API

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
    Task<List<Customer>> SearchAsync([QueryParam] string? name = null);

    [POST]
    Task<Customer> CreateAsync(Customer customer);

    [DELETE("/{id}")]
    Task DeleteAsync([PathParam] int id);
}
```

Each method needs an HTTP method attribute. `[PathParam]` fills the `{id}` in the path, `[QueryParam]` adds a query
string value, and a parameter with no attribute is the request body, sent as JSON. [Defining an API](defining-apis.md)
covers every attribute.

Build the project. If the interface has a mistake, such as a `{variable}` in a path with no matching parameter, the
build fails with an [EasyPeasy diagnostic](../diagnostics/index.md) that names the problem.

## Create a client

### With dependency injection

```csharp
builder.Services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"));
```

`ICustomerApi` can now be injected anywhere:

```csharp
public sealed class CustomerService(ICustomerApi customers)
{
    public Task<Customer> FindAsync(int id, CancellationToken cancellationToken) =>
        customers.GetAsync(id, cancellationToken);
}
```

The client is a typed client from `IHttpClientFactory`, so connection pooling and DNS refresh are handled for you, and
you can add handlers for logging, authentication and retries. See [Dependency injection and resilience](dependency-injection.md).

### Without dependency injection

```csharp
var customers = EasyPeasyClient.Create<ICustomerApi>("https://api.example.com/v1/");
```

This uses one `HttpClient` shared by every client created this way, with pooled connections that are recycled every two
minutes so DNS changes are picked up. Clients are cheap to create, but you can also keep one for the life of the app.

To control the `HttpClient` yourself, pass it in. EasyPeasy uses its `BaseAddress` and never disposes it:

```csharp
var http = new HttpClient { BaseAddress = new Uri("https://api.example.com/v1/") };
var customers = EasyPeasyClient.Create<ICustomerApi>(http);
```

## Call it

```csharp
Customer ann = await customers.GetAsync(42);
// GET https://api.example.com/v1/customers/42

List<Customer> matches = await customers.SearchAsync(name: "ann");
// GET https://api.example.com/v1/customers?name=ann
```

A response outside the 2xx range throws `ApiException`, which carries the status code and the response body.
[Responses and errors](responses-and-errors.md) shows how to get the status back as a value instead.

## How the URL is built

The request URL is the base address, then the interface's `[Path]`, then the method's path:

| Base address | Interface path | Method path | Request |
|---|---|---|---|
| `https://api.example.com/v1/` | `/customers` | `/{id}` | `https://api.example.com/v1/customers/42` |
| `https://api.example.com/v1` | `/customers` | (none) | `https://api.example.com/v1/customers` |
| `https://api.example.com/` | (none) | `status` | `https://api.example.com/status` |
| `https://api.example.com/v1/?key=abc` | `/customers` | (none) | `https://api.example.com/v1/customers?key=abc` |

Paths are always appended, so a leading `/` on `[Path]` never drops the `/v1` from the base address, as it would with
`new Uri(baseUri, "/customers")`. A query string in the base address is kept, and parameters are added after it.

## Next steps

- [Defining an API](defining-apis.md): every attribute, and how values are formatted.
- [Responses and errors](responses-and-errors.md): return types, `ApiException` and `ApiResponse<T>`.
- [Native AOT and trimming](native-aot.md): publish a client as a native executable.
- [Testing your clients](testing.md): unit test code that calls an EasyPeasy client.
