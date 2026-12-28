# DEAL Engine

The shared .NET resource layer used by DEAL and DEAL-JS. It provides local resource access and the common address-normalization contract consumed by higher-level local/remote providers.

## Address resolution contract

`Resource.Normalize(address, basePath)` resolves addresses consistently:

| Address | Resolution |
|---|---|
| `/lib/file` | Relative to `ApplicationDirectory` |
| `lib/file` | Relative to the process working directory (`Directory.GetCurrentDirectory()`) |
| `./lib/file` | Relative to the directory of the source file supplied as `basePath`; otherwise the active `CurrentDirectory` |
| `../lib/file` | Parent of that source-file directory; otherwise relative to the active `CurrentDirectory` |
| `~/lib/file` | Relative to the current user's home directory |
| `C:\\lib\\file` | Absolute drive-qualified local path |
| `\\\\server\\share\\file` | Absolute UNC path |

A `basePath` passed to `Normalize` is the explicit resolution context: supply the calling source-file path (or a directory ending in a separator) for local `./` and `../` addresses. Existing directories are treated as directories; other local paths are treated as source files and their parent directory is used. DEAL-JS supplies the current source identity when resolving nested `USE` statements.

A single leading slash is deliberately an application-root marker, not an operating-system volume-root marker. On POSIX systems, use a `file:///...` URI when an absolute filesystem path must be distinguished from an application-root address. Drive-qualified paths and UNC paths keep their normal meanings.

`CurrentDirectory` is the active source-directory context. Hosts may set `ApplicationDirectory` once to the project/application root; the Engine updates `CurrentDirectory` temporarily while compiling or executing a source file and restores it afterwards.

## Host configuration

`ApplicationDirectory` should be set to the directory that contains the application's root resources:

```csharp
engine.Resource.ApplicationDirectory = @"D:\Projects\MyApp";
```

Plain paths such as `lib/file` intentionally use the process working directory, not `ApplicationDirectory`. Source-relative addresses should be used for files beside or near the currently executing script.

## Regression tests

Run the standalone resource-path regression tests with:

```sh
dotnet run --project tests/ResourcePathRegressionTests.csproj
```

The tests cover application-root, process-working-directory, source-file-relative, parent-directory-relative, and explicit-base resolution.


## Tree and walker navigation

The current walker API distinguishes the element already passed from the element ready to be consumed:

- `Before` is the element at `Index - 2`.
- `Current` is the element at `Index - 1`.
- `Front` is the element at `Index` and is the next element returned by `Walk()`.
- `After` is the element at `Index + 1`.

Use `Front` for look-ahead checks before consuming the next element. `TokenWalker.Is(...)`, `TokenWalker.IsMatch(...)`, and `NodeWalker.Is(...)` follow this convention. `NodeWalker` also exposes `ProcedureBefore`, `ProcedureCurrent`, `ProcedureFront`, and `ProcedureAfter` to navigate procedure nodes independently of other node types.

`Node.Top` resolves to the first child when the node is an empty grouping node; otherwise it returns the node itself. `Node.Down` similarly resolves to the last child for an empty grouping node. Assigning either property updates the corresponding node, and `Node.Update(Node)` copies the source node's token, type, access type, location, and children.

## Cross-provider and remote URL resolution

The Engine owns local filesystem semantics. DEAL-JS's `UniversalResourceProvider` applies the same local rules and resolves HTTP(S) references with .NET `Uri` semantics:

- With an HTTP(S) base URL, `/assets/core.js` resolves from the remote origin root.
- With an HTTP(S) base URL, `./modules/core.js` and `../shared/core.js` resolve relative to the current remote resource.
- `//cdn.example.com/core.js` inherits the base URL's scheme.
- Absolute HTTP(S) URLs remain absolute; query strings, fragments, and escaped path segments are preserved.
- A plain path such as `deal/core` remains local and process-working-directory-relative, even when a remote source is active.

The local and remote meanings of a leading slash are therefore selected by the base context: application root for local resources, remote origin root for a remote URL base. See [Resource Address Resolution](docs/RESOURCE-ADDRESS-RESOLUTION.md) for the full contract, examples, migration guidance, and test matrix.

## Current DEAL command visibility and module imports

Module imports use the shared resource-address contract. Use `/module/path` for resources under the configured application root, `./module/path` or `../module/path` for dependencies relative to the importing source file, and an unprefixed path only when the process working directory is the intended base. Absolute drive/UNC paths, explicit `file:///...` URIs, and absolute HTTP(S) URLs retain their respective meanings. A leading slash is application-root-relative for local resources and origin-root-relative when resolving against an HTTP(S) source. `Reuse` forces a registered dependency to be processed again; it does not itself guarantee a fresh remote download.

```deal
Use /deal/core;
Use ./helpers/normalization;
Use ../shared/contracts;
Use https://example.org/modules/catalog.djs;
Reuse ./helpers/normalization;
```

Named DEAL action, function, and definition commands are attached to the global object by default while retaining their local binding. Prefix a command declaration with `Private` to keep it local, or with `Public` to explicitly request global attachment. The global reference is the `globalThis` object supplied to the DEAL.JS compilation wrapper. See the [DEAL.JS command-visibility and module-addressing reference](https://github.com/DEAL-X/DEAL-JS/blob/development/README.md) for examples and compiler behavior.

## DEAL.JS language integration

Engine supplies the shared resource-address and source-navigation foundation used by DEAL.JS. The language-level syntax that consumes this contract—including `USE`/`REUSE`, application-root and source-relative paths, `BY` invocation aliases, collection instructions, browser APIs, and Fetch—is documented in the [DEAL.JS language reference](https://github.com/DEAL-X/DEAL-JS/blob/development/README.md) and [quick-start guide](https://github.com/DEAL-X/DEAL-JS/blob/development/SAMPLE.md).
