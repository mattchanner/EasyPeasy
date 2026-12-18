# Defining an API

An EasyPeasy interface is an ordinary C# interface. Each method is one endpoint: an attribute gives its HTTP method and
path, and attributes on its parameters say where each argument goes in the request.

```csharp
[Path("/customers"), Header("X-Api-Version", "2")]
public interface ICustomerApi
{
    [GET("/{id}")]
    Task<Customer> GetAsync([PathParam] int id, CancellationToken cancellationToken = default);
}
```

The generator implements any interface that has a method with an HTTP method attribute, including methods it inherits
from other interfaces. The interface must be `public` or `internal`, and can't be generic.

## HTTP methods

| Attribute | Method |
|---|---|
| `[GET]` | GET |
| `[POST]` | POST |
| `[PUT]` | PUT |
| `[PATCH]` | PATCH |
| `[DELETE]` | DELETE |
| `[HEAD]` | HEAD |
| `[OPTIONS]` | OPTIONS |

Each takes an optional path, so `[GET("/{id}")]` is the same as `[GET, Path("/{id}")]`. A method needs exactly one of
these attributes.

For any other method, derive an attribute from `HttpMethodAttribute`. The class name, without `Attribute`, is the
method name:

```csharp
public sealed class PROPFINDAttribute(string? path = null) : HttpMethodAttribute(path);

[PROPFIND("/files/{name}")]
Task<HttpResponseMessage> PropertiesAsync([PathParam] string name);
```

## Paths

`[Path]` on the interface is added to every method's path, and both are appended to the client's base address. See
[how the URL is built](getting-started.md#how-the-url-is-built).

Variables in a path are written `{name}` and filled by a `[PathParam]` parameter:

```csharp
[GET("/orders/{orderId}/lines/{line}")]
Task<OrderLine> GetLineAsync([PathParam] int orderId, [PathParam("line")] int lineNumber);
```

Values are escaped with `Uri.EscapeDataString`, so a value can't add segments or a query string: `a/b?c` is sent as
`a%2Fb%3Fc`. A value of `.` or `..` would change the path even when escaped, so it throws `ArgumentException`, and a
`null` value throws `ArgumentNullException`.

Every `{variable}` needs a parameter, and every `[PathParam]` needs a variable. Either mistake is a build error:
[EP0009](../diagnostics/ep0009.md) and [EP0010](../diagnostics/ep0010.md).

## Parameters

| Attribute | Sends the value as | Name |
|---|---|---|
| `[PathParam]` | A `{variable}` in the path | The parameter name, or `[PathParam("name")]` |
| `[QueryParam]` | A query string parameter | The parameter name, or `[QueryParam("name")]` |
| `[QueryObject]` | One query parameter per property | Each property name, camelCased |
| `[HeaderParam("X")]` | A request header | The given header name |
| `[FormParam]` | A form field or multipart part | The parameter name, or `[FormParam("name")]` |
| `[Body]`, or no attribute | The request body | |
| (a `CancellationToken`) | Cancels the request | |

A parameter can have only one of these attributes ([EP0011](../diagnostics/ep0011.md)).

### Query parameters

```csharp
[GET]
Task<List<Customer>> SearchAsync(
    [QueryParam] string? name = null,
    [QueryParam("tag")] string[]? tags = null,
    [QueryParam] bool? active = null);

// SearchAsync("ann", ["vip", "uk"])
// GET .../customers?name=ann&tag=vip&tag=uk
```

`null` values are left out, so optional parameters with a `null` default disappear from the URL. Arrays, lists and
other sequences repeat the key once per item. To send many values from one object, use
[`[QueryObject]`](query-timeouts-auth.md#query-objects).

### Headers

```csharp
[GET("/{id}")]
Task<Customer> GetAsync([PathParam] int id, [HeaderParam("If-None-Match")] string? etag = null);
```

`null` is left out and sequences add the header once per item. Content headers such as `Content-Type` and
`Content-Language` apply to the request body, and are ignored when there is no body.

Fixed headers go on the interface or method with `[Header]`:

```csharp
[Header("X-Api-Version", "2")]
public interface ICustomerApi
{
    [GET, Header("X-Api-Version", "3"), Header("X-Trace", "on")]
    Task<List<Customer>> ListAsync();
}
```

When the same header is set more than once, the most specific wins: a method's `[Header]` replaces the interface's,
and a `[HeaderParam]` replaces both.

### The request body

A parameter without a binding attribute is the body. `[Body]` marks it explicitly, which reads better when a method
has several parameters. A method can have only one body ([EP0007](../diagnostics/ep0007.md)).

How the body is sent depends on its type:

| Body type | Sent as |
|---|---|
| `HttpContent` | As is |
| `Stream` | The stream's bytes, as `application/octet-stream` unless `[Produces]` says otherwise |
| `byte[]` | The bytes, as `application/octet-stream` unless `[Produces]` says otherwise |
| Anything else | Serialized for the media type in `[Produces]`: JSON by default |

A `string` body is serialized like any other value, so by default it is sent as a JSON string, quotes included. To send
plain text, add `[Produces(MediaType.TextPlain)]`.

> [!NOTE]
> A `Stream` body is disposed with the request once it has been sent. Pass a stream you no longer need.

### Forms

`[FormParam]` parameters are sent as `application/x-www-form-urlencoded`:

```csharp
[POST("/login")]
Task<Session> LoginAsync([FormParam("user_name")] string userName, [FormParam] string password);
// user_name=ann&password=...
```

`null` values are left out and sequences repeat the field. A method can't have both form fields and a body
([EP0008](../diagnostics/ep0008.md)).

### File uploads

A `FileInfo` or `FilePart` parameter, or a sequence of them, sends the request as `multipart/form-data`. Other
`[FormParam]` parameters become extra parts.

```csharp
[POST("/{id}/documents")]
Task UploadAsync([PathParam] int id, FilePart document, [FormParam] string? description = null);

await customers.UploadAsync(42, FilePart.FromFile("contract.pdf"), "Signed contract");

await using var stream = await GetScanAsync();
await customers.UploadAsync(42, new FilePart(stream, "scan.png", "image/png"));
```

The part's media type comes from `FilePart.ContentType`, or from the file extension when it isn't given. Files and
streams are disposed once the request has been sent.

To send ordinary form fields as multipart without a file, add `[Multipart]` to the method:

```csharp
[POST("/notes"), Multipart]
Task AddNoteAsync([FormParam] string title, [FormParam] string text);
```

In a multipart request, a `Stream` or `byte[]` field becomes a binary part, an `HttpContent` field is added as is, and
other values are formatted as text.

## Media types

| Attribute | Applies to | Effect |
|---|---|---|
| `[Consumes("type")]` | interface, method | The `Accept` header. Also picks the reader for a response that has no `Content-Type` |
| `[Produces("type")]` | interface, method | The serializer for the request body, and its `Content-Type` |

Both default to `application/json` (change it with `EasyPeasySettings.DefaultMediaType`). A method's attribute replaces
the interface's. Responses are read according to their own `Content-Type`, so an endpoint that answers in plain text
can still be read as a string or a number. The `MediaType` class has constants for common types. See
[Serialization](serialization.md) to add XML, images or your own format.

## How values are formatted

Path, query, header and form values are formatted the same way, using the invariant culture so the output never
depends on the machine's language settings:

| Value | Formatted as |
|---|---|
| `bool` | `true` / `false` |
| `DateTime`, `DateTimeOffset` | ISO 8601 round-trip format: `2026-12-18T09:30:00.0000000+00:00` |
| `DateOnly` | `2026-12-18` |
| `TimeOnly` | `09:30:00` |
| enum | Its name: `Active` |
| numbers and other `IFormattable` | Invariant culture: `1234.5` |
| anything else | `ToString()` |

To change this, implement `IUrlParameterFormatter` and set it on the settings:

```csharp
public sealed class UnixTimeFormatter : IUrlParameterFormatter
{
    public string? Format(object? value) => value switch
    {
        DateTimeOffset time => time.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
        _ => DefaultUrlParameterFormatter.Instance.Format(value),
    };
}

var settings = new EasyPeasySettings { UrlParameterFormatter = new UnixTimeFormatter() };
```

Return `null` from `Format` to leave a value out.

## Cancellation

A `CancellationToken` parameter cancels the request, and for `IAsyncEnumerable<T>` methods the enumeration too. Give it
a default value so callers can leave it out:

```csharp
[GET("/{id}")]
Task<Customer> GetAsync([PathParam] int id, CancellationToken cancellationToken = default);
```

A method can have only one ([EP0014](../diagnostics/ep0014.md)).

## Inheritance and default methods

Interfaces can inherit endpoints from other interfaces. Each method keeps the `[Path]` of the interface that declares
it:

```csharp
[Path("/health")]
public interface IHealthApi
{
    [GET] Task<string> PingAsync();
}

[Path("/customers")]
public interface ICustomerApi : IHealthApi
{
    [GET("/{id}")] Task<Customer> GetAsync([PathParam] int id);
}
// PingAsync() requests /health, GetAsync(1) requests /customers/1
```

Methods with a body (default interface methods) are left alone, which is a handy way to add convenience overloads:

```csharp
[GET("/{id}")]
Task<Customer> GetAsync([PathParam] int id, CancellationToken cancellationToken);

Task<Customer> GetAsync(int id) => GetAsync(id, CancellationToken.None);
```

Interfaces can't declare properties or events ([EP0002](../diagnostics/ep0002.md)).
