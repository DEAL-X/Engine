# Resource Address Resolution

This document defines the canonical address contract shared by DEAL Engine, DEAL.JS, and dependent DEAL-X applications. The Engine is authoritative for local filesystem paths; DEAL-JS extends that behavior with standard HTTP(S) URI resolution.

## Address forms

| Address | Local filesystem context | HTTP(S) base context |
|---|---|---|
| `/path/to/file` | Relative to the configured application root | Relative to the remote origin root |
| `path/to/file` | Relative to the process working directory | Remains local and process-working-directory-relative |
| `./path/to/file` | Relative to the calling source file's directory | Relative to the current remote resource |
| `../path/to/file` | Relative to the parent of the calling source file's directory | Relative to the parent URL |
| `~/path/to/file` | Relative to the current user's home directory | Local home-relative path |
| `C:\\path\\to\\file` | Absolute Windows drive path | Absolute local path |
| `\\\\server\\share\\file` | Absolute Windows UNC path | Absolute local path |
| `file:///path/to/file` | Absolute local file URI | Absolute local file URI |
| `https://example.com/path` | Absolute remote URL | Absolute remote URL |
| `http://example.com/path` | Absolute remote URL | Absolute remote URL |
| `//host/path` | Not a local path form; use UNC with backslashes on Windows | Scheme-relative URL inheriting the base scheme |

A single leading slash is intentionally context-sensitive. It means application-root-relative for a local address and origin-root-relative when an HTTP(S) base URL is supplied. Do not infer the base context from the address text alone.

## Local filesystem resolution

1. **Application root:** `/deal/core` resolves beneath `ApplicationRootDirectory`, never from the operating-system volume root.
2. **Process working directory:** `deal/core` resolves from `Directory.GetCurrentDirectory()`. It is not silently changed to the application root or source directory.
3. **Source file:** `./modules/core` and `../shared/core` resolve from the directory containing the source file that requested the resource.
4. **Home directory:** `~/Documents/project` resolves from the operating-system user profile. Arbitrary `~name` forms are not home expansion.
5. **Absolute paths:** drive-qualified and UNC paths remain absolute. On POSIX, use a `file:///...` URI when an absolute filesystem path must be distinguished from the leading-slash application-root marker.
6. **Normalization:** local separators and `.` / `..` segments are normalized with platform-appropriate .NET path APIs. Spaces and Unicode characters are valid path content.

The Engine's `Normalize(address, basePath)` accepts an explicit source context. Pass the calling source-file path as `basePath`; a directory may be passed directly when it ends in a directory separator or is an existing directory. If no source-file context is supplied, dot-relative addresses use the provider's active `CurrentDirectory` as a deterministic fallback. Ordinary unprefixed addresses continue to use the process working directory.

The host must configure `ApplicationRootDirectory` to the directory containing its application-level resources. For example:

```csharp
engine.Resource.ApplicationRootDirectory = AppContext.BaseDirectory;
```

The Engine updates `CurrentDirectory` while compiling or executing a sourced local file and restores the previous value afterward. DEAL-JS also passes the current source identity into nested local `USE` resolution so that each imported file resolves its own `./` and `../` dependencies.

## Remote URL resolution

When an HTTP(S) base URL is available, DEAL-JS resolves remote references using .NET `System.Uri` rules:

```text
Base: https://example.com/app/modules/main.djs

/path/core.js       -> https://example.com/path/core.js
./child.djs         -> https://example.com/app/modules/child.djs
../shared/core.js   -> https://example.com/app/shared/core.js
//cdn.example.com/x -> https://cdn.example.com/x
?mode=full          -> https://example.com/app/modules/main.djs?mode=full
#section            -> https://example.com/app/modules/main.djs#section
```

Absolute HTTP and HTTPS URLs remain absolute. Query strings, fragments, and percent-escaped path segments must not be decoded or rewritten as filesystem separators. A plain name such as `deal/core` is still local and process-working-directory-relative; it does not become a URL just because the current source is remote.

Remote-relative `USE` statements retain the original remote source URL as their base while the downloaded source is compiled. The temporary cache filename must not replace the original URL as the source context.

## DEAL examples

```deal
// Application-root-relative
Use /deal/core;

// Process working-directory-relative
Use deal/core;

// Source-file-relative
Use ./modules/core;

// Parent source directory
Use ../shared/library;

// Absolute remote URL
Use https://example.com/modules/core.djs;
```

For a remote source with base URL `https://example.com/app/main.djs`:

```deal
Use /assets/core.djs;       // https://example.com/assets/core.djs
Use ./modules/core.djs;     // https://example.com/app/modules/core.djs
Use ../shared/core.djs;     // https://example.com/shared/core.djs
Use //cdn.example.com/lib;  // https://cdn.example.com/lib
```

## Migration guidance

| Legacy or ambiguous form | Migrate to |
|---|---|
| `Use deal/core;` when the module belongs to the configured application resource root | `Use /deal/core;` |
| `Use deal/core;` when the module is intentionally resolved from the process working directory | Keep `Use deal/core;` |
| `Use ./core;` in a source file | Keep it; it is source-relative |
| `Use ../shared/core;` in a source file | Keep it; it is parent-source-relative |
| A remote sibling path assembled by string concatenation | Use `./` or `../` with the remote source URL as base |
| A remote origin-root path | Use `/path` only when an HTTP(S) base URL is active |

Do not add a leading slash mechanically. Classify each import by intent first. Nested imports must be reviewed independently because each source file establishes its own relative base.

## Compatibility and security

The contract does not impose a sandbox that rejects legitimate `../` traversal. Hosts that need isolation must enforce an explicit resource-access policy at the provider or deployment boundary. Resolution errors should remain visible; callers must not silently reinterpret malformed addresses as another address type. Malformed explicit `file:`, `http:`, or `https:` URIs raise `UriFormatException`; unsupported explicit URI schemes raise `NotSupportedException`.

## Regression tests

Run the Engine local-path suite:

```sh
dotnet run --project tests/ResourcePathRegressionTests.csproj
```

Run the DEAL-JS compiler and resource-address suite from the repository root:

```sh
dotnet run --project test/CompilerRegressionTests.csproj
```

The DEAL-JS suite covers local and remote address normalization plus a slash-prefixed application-root `USE` smoke test. Host-specific browser and network tests still require their configured runtime services.
