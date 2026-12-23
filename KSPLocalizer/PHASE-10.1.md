# Phase 10.1 — Shared engine

Version 0.2.0.0. Extract both sibling directories at the solution root, replacing the old CLI source directory (do not merge stale moved `.cs` files). Preserve the existing BuildProcessor and Files directories and solution. Add `KSPLocalizer.Core/KSPLocalizer.Core.csproj` to the existing solution if desired; the CLI project reference builds it automatically. The supplied baseline did not contain a solution file.

The core is a net8.0 library containing localization, delocalization, rules, translation exchange, backups, Roslyn/MSBuild analysis, diagnostics and preview generation. The CLI retains System.CommandLine and its argument normalization, help and version handling. VersionInfo.cs remains in the CLI directory for the existing version generator and is linked into the core. Existing Roslyn package references are retained in the CLI to preserve MSBuild host deployment.

## Host API

```csharp
using KspLocalizer;
using var output = new StringWriter();
using var errors = new StringWriter();
var result = LocalizationEngine.Execute(
    new[] { "scan", projectRoot, "--prefix=MyMod", "--diff" },
    output, errors);
```

The API accepts canonical tokens (command, root, `--flag`, `--name=value`), not shell quoting or legacy aliases. All ten commands use the same implementation. The optional applicationDirectory controls default localization.ini discovery; other relative paths use the host working directory. Exit codes are 0 success, 1 operational failure, 2 invalid arguments. Writers are caller-owned. Engine output and exit status no longer mutate Console.Out or Environment.ExitCode. The CLI parser still handles its own help and parse errors.

Operations are serialized and legacy mutable settings, rules, references, preview decisions and staged changes are reset before and after each operation. MSBuildLocator registration remains process-wide by design. Do not invoke the engine recursively from output callbacks or block a callback waiting for another operation. Direct internal helper calls are not covered by the public execution lock. This is an intermediate architecture, not a fully instance-based engine; cancellation, structured progress, immutable plans and GUI option models are deferred. Existing dry-run and commit behavior is unchanged.

Windows Release builds still invoke legacy packaging when the sibling release.cmd exists, unless SkipLegacyRelease=true. Standalone source archives lack the legacy packaging files. CI and the portable release script explicitly skip legacy packaging. The release script checks for the new core DLL.

## Verification

Three new engine tests cover repeated calls, failure isolation and commit/restore. Run from the CLI directory:

```
dotnet test Tests/KSPLocalizer.Tests.csproj -c Release -p:SkipLegacyRelease=true
```

Expected total: 110 tests (107 baseline plus three). Compilation and execution require a .NET 8 SDK; no execution was performed in the archive creation environment.
