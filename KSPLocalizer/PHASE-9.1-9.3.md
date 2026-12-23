# Phase 9.1–9.3: stabilization and regression coverage

Version unchanged: 0.1.5.247. Based on Phase 9 (the user reported all eight original tests passing on Windows).

## Changes
- Fix nullable output directory handling and reject numeric tag starts below one or outside Int32.
- Clear staged transaction changes after Finish, including dry runs and failures.
- Prepare backups in a staging directory and publish the prepared manifest by renaming the directory before any target writes. Abandoned staging directories cannot represent applied writes and are ignored by recovery and removed by clean. Missing manifests in published directories still fail closed.
- Reset existing localization scan state at load; skip backup/build files before parsing; sort legacy English CSV output by key for stable incremental output.
- Add isolated temporary-directory CLI integration tests and direct transaction tests. Disable xUnit parallel execution because the application has static state. Test CLI processes use the test runtime/dependency configuration to launch the application assembly.
- Collect Cobertura coverage with Coverlet on Windows and Linux CI and upload the results.

## Run
```
dotnet test Tests/KSPLocalizer.Tests.csproj -c Release --collect:"XPlat Code Coverage"
```
The workflow assumes this project is the repository root; adjust paths if it is nested.

## Coverage
New cases exercise invalid CLI options, read-only scan/import, commits, successive reverts, external edits, missing/corrupt backups, simulated prepared-run recovery, rollback after a blocked write, exclusive lock, cleanup, external output, UTF-16 BOM and byte-exact restoration, CSV/TSV/JSON exchange with Unicode and quoted text, invalid imports, incremental key and translation preservation, idempotence, unused keys, malformed CFG and duplicate definitions, shared language blocks and comments.

## Verification limits
The .NET SDK is not installed in the editing environment. New tests and compilation have not been executed here. CI has not been run. The prepared-run recovery test simulates interruption rather than killing a process mid-write. The lock test holds a competing file handle rather than launching simultaneous writers. No KSP runtime verification or filesystem-wide atomicity guarantee. Coverage results are pending. Further fault-injection and encoding cases may be warranted. Stages 9.4 onward are unchanged.
