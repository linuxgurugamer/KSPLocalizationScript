# Phase 9.9 — release candidate preparation

## Implemented

- CLI numeric separated-value compatibility and repeatable option token handling; regression tests.
- Case-insensitive C#/CFG extension discovery across platforms; regression test for uppercase localization CFG.
- XLIFF empty targets marked new; all needs-review-* states treated as unreviewed.
- Assembly/package version aligned with VersionInfo; rule profiles explicitly copied to publish output.
- Windows/Linux CI with regression tests, coverage, package smoke checks and synthetic benchmark.
- Portable framework-dependent release packaging script with dependency checks and SHA-256 checksum; consolidated README.

## Acceptance gates (not yet executed in this environment)

1. Run all tests on Windows and Linux; resolve all failures, including the previously reported Phase 9.7 parser regression. Expected 102 test cases. Review compiler warnings.
2. Run against a disposable copy of a real KSP 1.12.x mod. Scan with evaluated project analysis and actual KSP/Unity references, inspect diff, commit, build the mod, then validate. Verify second update is idempotent and revert restores original bytes.
3. In a disposable KSP install, put the generated localization CFG under GameData (not PluginData) and install the rebuilt mod. Verify English part titles/descriptions, PAW labels/events/actions, IMGUI labels, screen messages, Unicode and formatted placeholders. Switch to a supported translated language and restart KSP; verify translation selection and reordered placeholders. Inspect KSP.log for missing keys and exceptions. Test with ModuleManager if the mod uses it. Do not use an existing save for initial smoke testing.
4. Run the synthetic benchmark at 100, 1000 and 5000 file pairs; record elapsed time, SDK, OS and hardware. Repeat on a representative large mod copy. No performance threshold is claimed; establish one from measured baselines.
5. Run release.py on both platforms. Check dependency audit with `dotnet list KSPLocalizer.csproj package --vulnerable --include-transitive`. Extract the archive into a clean directory and test with the .NET 8 runtime. Evaluated project mode also needs an SDK. Check upstream licensing and include the repository's actual license before distribution; it is absent from this source baseline.
6. Review all prior phase limitations: unsupported C# constructs, semantic matching gaps, CFG parser limits, whole-file diffs, incomplete diagnostic reporting, shared CLI options, PO plural/escape support, XLIFF inline markup and exchange interoperability. Do not claim these resolved by release preparation.
7. Record actual test results, KSP version, mod tested, benchmark timings, dependency audit and package checksum. Release only after acceptance gates pass.

No .NET SDK or KSP installation is available in the authoring environment. No compiled binary, measured performance or runtime compatibility claim is made. CI workflow belongs at the repository root .github/workflows if this project is nested in a larger repository.
