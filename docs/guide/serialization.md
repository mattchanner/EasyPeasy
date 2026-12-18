# Serialization

Request bodies and responses are converted by media type handlers, one per media type, kept in
`EasyPeasySettings.MediaTypeHandlers`. Out of the box there are handlers for JSON and plain text. Add-on packages cover
XML and images, and you can register your own for anything else.

## JSON

JSON uses System.Text.Json with `JsonSerializerDefaults.Web`: property names are camelCase when writing and
case-insensitive when reading, and numbers can be read from strings.

```csharp
public sealed record Customer(int Id, string Name);
// Sent as {"id":1,"name":"Ann"}
```

Bodies are serialized while they are sent, and responses are deserialized from the network stream, so neither is
buffered in memory first.

### Custom options

Pass your own `JsonSerializerOptions` to change naming, converters or anything else:

```csharp
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    Converters = { new JsonStringEnumConverter() },
};

services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/"), settings =>
    settings.MediaTypeHandlers = MediaTypeHandlerRegistry.CreateDefault(json));
```

Without dependency injection:

```csharp
var settings = new EasyPeasySettings { MediaTypeHandlers = MediaTypeHandlerRegistry.CreateDefault(json) };
var customers = EasyPeasyClient.Create<ICustomerApi>("https://api.example.com/", settings);
```

Clients created without custom options share one read-only `JsonSerializerOptions`, so System.Text.Json's cache of
type information is built once for the whole app. If you create options yourself, create them once and reuse them for
the same reason.

For trimmed and Native AOT apps, set `TypeInfoResolver` to a `JsonSerializerContext`. See
[Native AOT and trimming](native-aot.md).

## Plain text

`text/plain`, `text/html` and other `text/*` responses are read as strings. If the method returns a number, `bool`,
`Guid`, date or enum, the text is converted to it. To send a text body, mark the method
`[Produces(MediaType.TextPlain)]`; otherwise a `string` body is sent as a JSON string.

## How a handler is chosen

For a request body, the media type is the method's `[Produces]` type, or `EasyPeasySettings.DefaultMediaType`. For a
response, it's the response's `Content-Type`, then the method's `[Consumes]` type, then the default. The handler for that
media type is found in this order:

1. A handler registered for exactly that media type.
2. For a `+json` type such as `application/problem+json` or `application/vnd.github+json`, the `application/json`
   handler.
3. For a `+xml` type, the `application/xml` handler.
4. For any other `text/*` type, the `text/plain` handler.

If none matches, the call throws `EasyPeasyException` naming the media type. A response read as `string` falls back to
plain text rather than failing.

## XML

```shell
dotnet add package EasyPeasy.Xml
```

```csharp
using EasyPeasy.Xml;

services.AddEasyPeasyClient<ILegacyApi>(new Uri("https://legacy.example.com/"), settings =>
    settings.MediaTypeHandlers.AddXml());

[Consumes(MediaType.ApplicationXml), Produces(MediaType.ApplicationXml)]
public interface ILegacyApi
{
    [GET("/orders/{id}")]
    Task<Order> GetOrderAsync([PathParam] int id);
}
```

`AddXml()` registers `DataContractSerializer` for `application/xml` and `text/xml`, which matches how EasyPeasy 2.x
read and wrote XML. Types need `[DataContract]` and `[DataMember]` attributes, or follow the serializer's defaults.

`DataContractSerializer` uses reflection, so the XML handler isn't compatible with trimming or Native AOT, and the
compiler warns if you use it in a project that is.

## Images

```shell
dotnet add package EasyPeasy.SkiaSharp
```

```csharp
using EasyPeasy.SkiaSharp;

settings.MediaTypeHandlers.AddSkiaSharpImages(quality: 90);

[GET("/{id}/photo"), Consumes(MediaType.ImageJPG)]
Task<SKBitmap> GetPhotoAsync([PathParam] int id);

[PUT("/{id}/photo"), Produces(MediaType.ImagePNG)]
Task SetPhotoAsync([PathParam] int id, SKBitmap photo);
```

Responses can be read as `SKBitmap`, `SKImage` or `SKData`, and bodies of those types are encoded in the format of the
method's `[Produces]` type. PNG, JPEG, WebP, GIF and BMP are registered. `quality` applies to lossy formats.

If you only need the bytes, you don't need this package: return `byte[]` or `Stream` and send `byte[]` or `Stream`
bodies.

## Writing your own handler

Implement `IMediaTypeHandler` and register it for a media type. This one uses
[MessagePack for C#](https://github.com/MessagePack-CSharp/MessagePack-CSharp):

```csharp
public sealed class MessagePackHandler(MessagePackSerializerOptions? options = null) : IMediaTypeHandler
{
    public HttpContent Serialize(object? value, Type type, string mediaType)
    {
        var content = new ByteArrayContent(MessagePackSerializer.Serialize(type, value, options));
        content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        return content;
    }

    public async ValueTask<object?> DeserializeAsync(HttpContent content, Type type, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        return await MessagePackSerializer.DeserializeAsync(type, stream, options, cancellationToken);
    }
}
```

```csharp
settings.MediaTypeHandlers.Register("application/x-msgpack", new MessagePackHandler());

[Consumes("application/x-msgpack"), Produces("application/x-msgpack")]
public interface ITelemetryApi { ... }
```

- `Serialize` receives the declared type of the body parameter, which matters for polymorphic serializers. It can return
  content that serializes lazily as it is sent, as the JSON handler does.
- `DeserializeAsync` should honour the cancellation token, and must not dispose the `HttpContent`. EasyPeasy disposes
  the response itself.
- To support methods that return `IAsyncEnumerable<T>` for your media type, implement `IStreamingMediaTypeHandler`
  instead, which adds `DeserializeAsyncEnumerable<T>`.

Registering a handler for a media type replaces the existing one, so `Register(MediaType.ApplicationJson, ...)` swaps out
the JSON handler entirely. `Remove` takes one away.
