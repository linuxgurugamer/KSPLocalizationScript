# Phase 9 — stabilization (initial pass)

Baseline: Phase 8, version 0.1.5.247 unchanged.

- Added xUnit regression project and Windows/Linux GitHub Actions workflow (place workflow at repository root if this directory is nested).
- Added explicit C# `// LOC_KEY Test_Open` directive for eligible direct string arguments. Keys must use the configured prefix; conflicting text fails before commit. Distinct explicit keys can represent identical text. A line containing multiple eligible strings should not use this directive.
- Reject invalid prefixes, invalid numeric start input, unsafe brace-containing C# strings and missing JSON translation fields.
- Ignore build and backup directories when loading localization dictionaries; bound legacy regex matching time.

Run `dotnet test Tests/KSPLocalizer.Tests.csproj -c Release` from this directory. Tests cover database collisions, explicit keys, C# rewriting/idempotence/interpolation/exclusion, CFG hierarchy and malformed input, and rule precedence.

Not executed here: .NET SDK is unavailable. KSP runtime behavior, full semantic binding, named arguments, composite formatting, translator comments, detailed diffs, CLI migration and exchange formats remain outstanding. This is not a production certification.
