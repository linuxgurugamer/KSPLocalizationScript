# KSPLocalizer 0.3.0.0

A .NET 8 desktop and command-line tool for localizing Kerbal Space Program 1 C# and CFG source. Run against a clean, version-controlled copy of your mod. Install the .NET 8 SDK for building and evaluated project analysis; the framework-dependent executable requires the .NET 8 runtime.

## Build and quick start

```sh
dotnet build KSPLocalizer.csproj
dotnet run --project KSPLocalizer.csproj -- scan /path/to/mod --prefix=MyMod --diff
dotnet run --project KSPLocalizer.csproj -- localize /path/to/mod --prefix=MyMod
```

For published builds use `dotnet KSPLocalizer.dll` in place of `dotnet run --project KSPLocalizer.csproj --`. Use `--help` or `scan --help` for options. Legacy root-first syntax is retained.

## Commands

| Command | Purpose |
|---|---|
| scan | Dry-run localization |
| localize / update | Apply localization / preserve existing keys and add new ones |
| validate | Check definitions, references and placeholders |
| report | Translation coverage and missing, outdated, unverified and obsolete keys |
| export / import | Translator exchange |
| revert | Restore latest managed transaction; refuses conflicting edits |
| clean | Remove managed backup history |

Use `--outdir=PATH` to place dictionaries in a mod's GameData directory for distribution. KSP does not load localization CFGs in PluginData. Keep translator sidecars and history in source control; only runtime CFGs need distribution. `--csonly`, `--cfgonly`, repeatable `--excludedir=DIR`, `--rules=PATH`, `--inifile=PATH`, `--numerictags=1000` and `--maxLength=N` customize extraction.

## C# analysis

Default syntax analysis is conservative. Use `--semantic --reference=DLL` (repeatable), `--discover-references`, or `--project=PATH` / `--solution=PATH` with `--configuration=Release` and `--framework=TFM` for evaluated project analysis. `--validate-semantic` checks for introduced compilation diagnostics and binding changes. Restore the analyzed project first. Unsupported or unsafe expressions may remain untranslated. See PHASE-9.4.md.

Trailing directives: `// LOC_CONTEXT FileAction | LOC_COMMENT Button text | LOC_GROUP FileManagement`. `LOC_IGNORE` skips the line; `LOC_KEY MyMod_Key` supplies a key. Metadata is saved in localization-metadata.json. See PHASE-9.5.md and PHASE-7.md for rules.

## Previews and transactions

`scan --diff --summary --verbose` previews changes. `--diff-file=PATH` and `--report-file=PATH` create explicit output files even during dry runs; existing destinations are protected. Diffs are whole-file hunks for supported UTF-8 files. `--diagnostics=json` emits the plan. Managed backups support revert; do not clean them until satisfied. Exit codes: 0 success, 1 operational/validation failure, 2 usage error (some legacy validation paths differ).

## Translation workflow

```sh
dotnet KSPLocalizer.dll export /path/to/mod --language=de-de --format=xliff --file=German.xlf --reuse-translations
dotnet KSPLocalizer.dll import /path/to/mod --language=de-de --format=xliff --file=German.xlf
dotnet KSPLocalizer.dll report /path/to/mod --language=de-de --strict
```

Formats: csv, tsv, json, xliff (1.2), po, pot (export only). Review outdated and suggested translations before import. Clear PO fuzzy flags, set XLIFF target state to translated, or set CSV/TSV/JSON Status to Translated. History is transactional and exact-context suggestions are opt-in. Existing translations without history are unverified. Strict reporting fails for missing/outdated entries, not unverified entries. PO plurals and XLIFF inline markup are unsupported. See PHASE-9.8.md.

## Testing and release

```sh
dotnet test Tests/KSPLocalizer.Tests.csproj -c Release
python scripts/benchmark.py bin/Release/net8.0/KSPLocalizer.dll --files 1000 --runs 3
python scripts/release.py --output release-candidate
```

Python 3.9+ is needed for the optional scripts. The release script tests, publishes, checks dependencies, smoke-tests the CLI and produces a ZIP and SHA-256 checksum. See PHASE-9.9.md for the mandatory runtime and release acceptance checklist. The source archive is not a tested binary release.
