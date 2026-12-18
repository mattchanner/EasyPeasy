# Native AOT and trimming

Native AOT compiles your app ahead of time into a single native executable: it starts in milliseconds, uses less
memory, and doesn't need the .NET runtime installed. In exchange, code can't generate new code at runtime, and
reflection only works on what the compiler can see.

Most REST client libraries build requests with reflection. EasyPeasy doesn't: the source generator writes the code
for every method while you build, so there's nothing left to discover at runtime. EasyPeasy's own CI publishes a
client with Native AOT on every change, and fails if the compiler reports a single trimming or AOT warning.

The one thing you need to supply is JSON metadata for your own types.

## 1. Turn on Native AOT

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```

With this set, the compiler also warns about AOT problems while you develop, not only when you publish.

## 2. Describe your JSON types

System.Text.Json needs a `JsonSerializerContext` that lists every type sent or received, so it can generate the
serialization code at build time:

```csharp
using System.Text.Json.Serialization;

public sealed record Customer(int Id, string Name);

[JsonSerializable(typeof(Customer))]
[JsonSerializable(typeof(List<Customer>))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
```

List the exact types your interface uses:

| Method | Needs |
|---|---|
| `Task<Customer> GetAsync(...)` | `Customer` |
| `Task<List<Customer>> SearchAsync(...)` | `List<Customer>` |
| `Task<Customer[]> AllAsync()` | `Customer[]` |
| `Task<ApiResponse<Customer>> TryGetAsync(...)` | `Customer` |
| `IAsyncEnumerable<Customer> ExportAsync()` | `Customer` |
| `Task CreateAsync(Customer customer)` | `Customer` |

## 3. Give the context to EasyPeasy

```csharp
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJsonContext.Default };

services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.example.com/v1/"), settings =>
    settings.MediaTypeHandlers = MediaTypeHandlerRegistry.CreateDefault(json));
```

Creating `JsonSerializerOptions` with `JsonSerializerDefaults.Web` keeps the same camelCase naming that EasyPeasy uses
by default. The `[JsonSourceGenerationOptions]` on the context only applies when you use the context's own options.

## 4. Publish

```shell
dotnet publish -c Release -r linux-x64
```

Use the runtime identifier for your target: `win-x64`, `linux-arm64`, `osx-arm64` and so on. The executable is in
`bin/Release/net10.0/<rid>/publish/`.

## What works

Everything in the core package and `EasyPeasy.Extensions.DependencyInjection`, including query objects, timeouts,
bearer tokens, streaming with `IAsyncEnumerable<T>`, multipart uploads and `IHttpClientFactory` handlers.

Not supported:

- **`EasyPeasy.Xml`**: `DataContractSerializer` relies on reflection. The compiler warns (IL2026) when you call
  `AddXml()` in an AOT project.
- **JSON without a context**: if no `TypeInfoResolver` is set, there is no metadata to use, and the first call throws
  `NotSupportedException`.

## Troubleshooting

**`NotSupportedException: JsonTypeInfo metadata for type 'X' was not provided`**: add `[JsonSerializable(typeof(X))]`
to your context. Check the table above: `List<Customer>` and `Customer[]` are different types and each needs its own
entry.

**It works with `dotnet run` but fails when published**: `dotnet run` uses the normal JIT runtime, which allows
reflection. Test the published executable, or add a test that runs it, as EasyPeasy's own
[AOT smoke test](https://github.com/mattchanner/EasyPeasy/tree/master/tests/EasyPeasy.AotSmokeTest) does.

**Trimming without AOT**: everything here applies to `<PublishTrimmed>true</PublishTrimmed>` too. Trimmed apps keep
the JIT but remove unused code, so the same JSON metadata is needed.
