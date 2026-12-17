# DEAL Engine

The shared .NET resource layer used by DEAL and DEAL-JS. It provides local resource access and the common address-normalization contract consumed by higher-level local/remote providers.

## Address resolution contract

`Resource.Normalize(address, basePath)` resolves addresses consistently:

| Address | Resolution |
|---|---|
| `/lib/file` | Relative to `ApplicationRootDirectory` |
| `lib/file` | Relative to the process working directory (`Directory.GetCurrentDirectory()`) |
| `./lib/file` | Relative to the directory of the source file supplied as `basePath`; otherwise the active `CurrentDirectory` |
| `../lib/file` | Parent of that source-file directory; otherwise relative to the active `CurrentDirectory` |
| `~/lib/file` | Relative to the current user's home directory |
| `C:\\lib\\file` | Absolute drive-qualified local path |
| `\\\\server\\share\\file` | Absolute UNC path |

A `basePath` passed to `Normalize` may be a source-file path or a directory. Existing directories and paths ending in a directory separator are treated as directories; other local paths are treated as files and their parent directory is used.

A single leading slash is deliberately an application-root marker, not an operating-system volume-root marker. Use a drive-qualified path or a `file://` URI when an absolute filesystem address is required on platforms where those forms are available. UNC paths keep their normal meaning.

`CurrentDirectory` is the active source-directory context. Hosts may set `ApplicationRootDirectory` once to the project/application root; the Engine updates `CurrentDirectory` temporarily while compiling or executing a source file and restores it afterwards.

## Host configuration

`ApplicationRootDirectory` should be set to the directory that contains the application's root resources:

```csharp
engine.Resource.ApplicationRootDirectory = @"D:\Projects\MyApp";
```

Plain paths such as `lib/file` intentionally use the process working directory, not `ApplicationRootDirectory`. Source-relative addresses should be used for files beside or near the currently executing script.

## Regression tests

Run the standalone resource-path regression tests with:

```sh
dotnet run --project tests/ResourcePathRegressionTests.csproj
```

The tests cover application-root, process-working-directory, source-file-relative, parent-directory-relative, and explicit-base resolution.
