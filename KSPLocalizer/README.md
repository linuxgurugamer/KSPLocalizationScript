# KSPLocalizer 0.3.0.0

See the [User Guide](USER_GUIDE.md) for platform-specific instructions.

A .NET 8 desktop and command-line tool for localizing Kerbal Space Program 1 C# and CFG source. Run against a clean, version-controlled copy of your mod. Install the .NET 8 SDK for building and evaluated project analysis; the framework-dependent executable requires the .NET 8 runtime.

## Desktop GUI

The Avalonia desktop application shares the localization engine with the CLI. From the KSPLocalizer source directory, launch it with `dotnet run --project ../KSPLocalizer.GUI/KSPLocalizer.GUI.csproj -c Release`. See the [GUI User Guide](GUI_USER_GUIDE.md) for installation, workflows and limitations, and the [release checklist](RELEASE_CHECKLIST.md) before distributing binaries.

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

## Missing English localization keys

Localization and update continue when existing source references lack English definitions. Missing keys are reserved against accidental automatic reuse and reported with source locations after processing. Validation still fails on missing keys. Existing definitions are preserved. Duplicate definitions and malformed localization dictionaries remain errors.

Use `--recover-missing` with `localize`, `update` or `scan` to plan marked English placeholders derived from key names. Review the original wording and formatting arguments before removing the `[TODO: recover original English]` marker. Validation rejects referenced unreviewed placeholders. Recovery uses managed backups and respects dry runs. The post-processing check compares previously discovered references against the final planned dictionary, not a full rescan of staged source files. Translation commands retain their existing validation policy.

## Reverse localization

`KSPLocalizer delocalize <root> --dry-run --diff` previews replacing existing localization references with dictionary text, including dictionaries created by other tools. English (`en-us`) is the default; use `--language=de-de` to select another language. All key prefixes are included unless `--prefix` is explicitly supplied. `--outdir` adds a dictionary search directory. `--csonly`, `--cfgonly`, `--excludedir`, `--defines`, preview/report options and managed backups are supported. Remove `--dry-run` to apply; use `revert` to restore the latest transaction. Dictionaries and imports are preserved. `--strict` aborts before commit if a recognized reference cannot be converted.

Supported: literal-key Localizer.Format calls (short or fully qualified), known KSP attribute fields, and exact CFG tag values. Simple sequential `<<1>>`, `<<2>>` placeholders become `System.String.Format` calls; KSP-specific grammar, repeated/reordered slots, explicit arrays and dynamic keys are not reconstructed. Formatting culture and overload behavior may differ from KSP. C# matching is syntax-only and does not verify symbol identity or semantic equivalence; review the diff and compile/test the result. Inactive preprocessor branches are not processed. Dictionary deletion and unused import removal are deliberately not automatic.

## Shared engine (Phase 10.1)

The CLI references the sibling `KSPLocalizer.Core` project. Extract both directories together. Existing solutions can add the core project as a project reference; see [PHASE-10.1.md](PHASE-10.1.md).
