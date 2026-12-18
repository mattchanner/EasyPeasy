# Diagnostics

EasyPeasy checks your interfaces while it generates the client, so mistakes show up as build errors with a squiggle in the editor, not as exceptions at run time. Every diagnostic is an error: an interface with one isn't generated until it's fixed. In Visual Studio and Rider, the code in the error list links to its page here.

| ID | Title |
| --- | --- |
| [EP0001](ep0001.md) | Method has no HTTP method attribute |
| [EP0002](ep0002.md) | Unsupported interface member |
| [EP0003](ep0003.md) | Generic methods are not supported |
| [EP0004](ep0004.md) | Generic interfaces are not supported |
| [EP0005](ep0005.md) | Unsupported return type |
| [EP0006](ep0006.md) | ref, out and in parameters are not supported |
| [EP0007](ep0007.md) | More than one body parameter |
| [EP0008](ep0008.md) | Body and form parameters cannot be combined |
| [EP0009](ep0009.md) | Path variable has no parameter |
| [EP0010](ep0010.md) | Path parameter is not in the path |
| [EP0011](ep0011.md) | Parameter has more than one binding attribute |
| [EP0012](ep0012.md) | Interface is not accessible |
| [EP0013](ep0013.md) | Method has more than one HTTP method attribute |
| [EP0014](ep0014.md) | More than one CancellationToken parameter |
| [EP0015](ep0015.md) | Timeout must be greater than zero |
| [EP0016](ep0016.md) | Query object has no readable properties |

## When an interface has errors

The generator skips an interface with errors, and `EasyPeasyClient.Create<T>()` throws an `EasyPeasyException` saying no client was generated. Fix the build errors first: the run-time exception is a consequence, not a separate problem.
