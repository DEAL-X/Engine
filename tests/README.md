# Engine regression tests

Run the local resource-address regression suite from the repository root:

```sh
dotnet run --project tests/ResourcePathRegressionTests.csproj --configuration Release
```

The suite validates the Engine-owned local path contract: application-root paths, process-working-directory paths, source-file-relative paths, parent-relative paths, home-relative paths, explicit bases, and path normalization. The cross-provider HTTP(S) URI contract is implemented by DEAL-JS and is covered by the DEAL-JS compiler regression suite.

The Engine project currently has no separate `sample/` directory. Its public usage examples and the canonical address contract are documented in the root [README](../README.md) and [Resource Address Resolution](../docs/RESOURCE-ADDRESS-RESOLUTION.md).
