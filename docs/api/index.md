# API reference

The public types of the EasyPeasy packages, generated from their XML documentation.

| Package | Namespace | What's in it |
| --- | --- | --- |
| `EasyPeasy` | [EasyPeasy](EasyPeasy.yml) | `EasyPeasyClient`, `EasyPeasySettings`, `ApiResponse<T>`, `ApiException`, `FilePart` and `IMediaTypeHandler`. |
| `EasyPeasy` | [EasyPeasy.Handlers](EasyPeasy.Handlers.yml) | The built-in JSON and plain text handlers. |
| `EasyPeasy` | [EasyPeasy.Attributes](EasyPeasy.Attributes.yml) | `[GET]`, `[Path]`, `[PathParam]`, `[QueryParam]`, `[QueryObject]`, `[Timeout]` and the other attributes you put on interfaces. |
| `EasyPeasy.Extensions.DependencyInjection` | [Microsoft.Extensions.DependencyInjection](Microsoft.Extensions.DependencyInjection.yml) | `AddEasyPeasyClient<T>()`. |
| `EasyPeasy.Xml` | [EasyPeasy.Xml](EasyPeasy.Xml.yml) | The XML media type handler. |
| `EasyPeasy.SkiaSharp` | [EasyPeasy.SkiaSharp](EasyPeasy.SkiaSharp.yml) | The image media type handler. |

The generated clients call into `EasyPeasy.Runtime`, which is public only so generated code can reach it. It isn't listed here and may change between minor versions.
