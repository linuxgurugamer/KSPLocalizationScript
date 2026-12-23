# KSPLocalizer desktop user guide

Version 0.3.0.0 — Kerbal Space Program 1

## Installation and launch

Extract the entire platform archive into a writable directory. Install the matching architecture of the .NET 8 runtime. For building from source or evaluated MSBuild analysis, install the .NET 8 SDK. Keep all published dependencies alongside the executable.

| Platform | Package RID | Launch |
|---|---|---|
| Windows | win-x64 / win-arm64 | Double-click KSPLocalizer.GUI.exe |
| Linux | linux-x64 / linux-arm64 | `./KSPLocalizer.GUI` from a graphical session |
| macOS | osx-x64 / osx-arm64 | `./KSPLocalizer.GUI` from Terminal |

Linux needs Avalonia native dependencies including X11 and fontconfig. On Unix extract with `tar -xzf archive.tar.gz`; if executable permissions are missing, use `chmod +x KSPLocalizer.GUI`. macOS packages are not signed or notarized; review OS security warnings and verify the package before opening. These are portable archives, not installers.

From the KSPLocalizer source directory (with Core and GUI sibling directories):

```sh
dotnet run --project ../KSPLocalizer.GUI/KSPLocalizer.GUI.csproj -c Release
```

In Visual Studio, add the GUI project to the solution, set it as startup project and press F5. The CLI remains a separate executable.

## First localization

1. Commit or back up your mod source. Open its root directory in the GUI.
2. In Settings, set a unique key prefix, e.g. `MyMod`, and dictionary output directory, e.g. `GameData/MyMod/Localization`. KSP does not load runtime localization CFGs from PluginData. Save a named profile if desired.
3. Open Localize. Choose C#, CFG or both; configure exclusions and rules as needed. Run Scan or Preview.
4. Open Output and review the log and each proposed file. Select unified diff or full before/after comparison. Save a patch if needed.
5. Return to Localize, acknowledge changes and Apply. Apply recalculates from current files and options; review again if anything changed.
6. Run Validate, rebuild the mod and test in KSP. Distribute the runtime localization CFGs alongside the mod.

KSPLocalizer extracts text; it does not automatically translate it or modify compiled DLLs. Keep translator metadata and history in source control.

## Pages and workflows

| Page | Use | CLI equivalent |
|---|---|---|
| Overview | Application summary | `--help` |
| Localize | Scan, preview, apply | `scan`, `localize` |
| Update | Add new keys while preserving existing keys | `update` |
| Delocalize | Reconstruct source text from dictionaries | `delocalize` |
| Validate | Check keys, definitions and placeholders | `validate` |
| Translations | Review, stage, import/export translations | `report`, `import`, `export` |
| Rules | Edit and validate rule profiles | `--rules` with an INI file |
| Analysis | Configure syntax or semantic C# analysis | `--semantic`, `--project`, `--solution` |
| Backups | Inspect sessions, restore, clean | `revert`, `clean` (history inspection is GUI-specific) |
| Output | Review logs and file snapshots | `--diff`, `--diff-file`, `--verbose` |
| Settings | Profiles, recent projects and appearance | CLI options supplied per invocation |

### Updating and reverse localization

Use Update for an already localized mod. Preview before applying and validate afterward. Delocalize defaults to all prefixes unless a prefix filter is enabled; select the language containing the original text. It reconstructs supported source expressions, not exact original formatting or unsupported dynamic expressions. Use Backups for exact restoration of managed changes instead.

### Semantic analysis

Start with syntax mode. Lightweight semantic mode accepts assembly references and discovery; Project and Solution modes evaluate MSBuild with configuration and optional target framework. Restore the selected project first and ensure KSP assembly references resolve. Manual definitions are not accepted in project/solution modes. Enable semantic rewrite validation to check proposed changes. Analysis is a C# dry run; enable use of analysis settings for forward localization. Settings are session-only and do not apply to Delocalize.

### Translation editing

Select the target language and dictionary directory, then Load / reload translations. Search keys, English, translations and context; filter by status. Missing, outdated, unverified and suggested entries require review. Select an entry, edit its translation, then Stage selected translation / accept suggestion. Preserve placeholders and KSP formatting. Inspect revision history when available. Preview staged edits, review Output, then confirm and Apply staged edits. Discard staged edits to abandon them. Staged edits are tied to the loaded project, directory and language and are lost on exit. Blank edits do not delete entries; obsolete keys are reported rather than editable.

Exchange formats: JSON, CSV, TSV, XLIFF 1.2 and PO support import/export; POT is export only. Export reads saved dictionaries, not staged edits. Review suggestions and outdated translations before import. See the CLI [User Guide](USER_GUIDE.md) for format-specific review markers and restrictions. Translation memory uses matching language, English and context; it is not machine translation.

### Rules

Open a bundled or custom INI profile or create a new one. Select a section, enter a pattern, add/update/remove rules, inspect the generated configuration and validate. Save to a new filename and activate the saved profile; save the project profile in Settings to persist its path. Existing files are protected from overwrite. Comments and original formatting are not preserved. Validation checks syntax, not whether a pattern matches source. See the CLI guide for rule syntax and precedence.

### Backups and cancellation

Refresh Backups to inspect sessions, files and checksums. Restore the newest eligible session first; restoration verifies checksums again and refuses conflicting external edits. Created files are removed on restore. Cleanup permanently removes managed backup history and requires confirmation; do not clean until satisfied. Legacy backups are untouched. Restoration is session-wide, not per-file.

During processing, the activity bar is indeterminate and the log updates periodically. Cancel is cooperative; long Roslyn/MSBuild calls may delay it. Cancellation before commit leaves source unchanged; commit and rollback are not interrupted. Exit code 130 indicates cancellation. Backup operations are not cancellable. Explicit report/patch files may already exist after cancellation.

## Troubleshooting

| Symptom | Action |
|---|---|
| GUI does not start | Check `dotnet --list-runtimes`, architecture and complete extraction; launch from terminal for errors. |
| MSBuild analysis fails | Install SDK, restore project, check configuration/framework and KSP references. |
| No changes found | Check root, scope, exclusions, prefix and rules; unsupported expressions may be skipped. |
| Diff fails | Disable console diff for unsupported encodings or paths outside the root. |
| Missing key in KSP | Verify exact key spelling, loaded language CFG and GameData placement; rebuild mod. |
| Import rejected | Check source English, duplicate keys, placeholders, review status and CFG safety. |
| Restore refused | Inspect current file changes and checksums; preserve external edits and restore newest session first. |
| Settings cannot save | Preserve and repair or rename the malformed gui-settings.json, then restart. |

Settings are stored under LocalApplicationData/KSPLocalizer/gui-settings.json. Concurrent GUI instances are not coordinated. Operation-specific options may reset when navigating. Output retains only the latest operation's snapshots; side-by-side panes show full files rather than aligned hunks. For advanced CLI options see [User Guide](USER_GUIDE.md).

### Open preview lines in an editor

Double-click a numbered line in either preview mode. By default the system file association opens the saved file without a line jump. For VS Code, enter its executable path (not a batch script), then enter `--goto` and `{file}:{line}` on separate argument lines. Save editor settings to retain them. Proposed lines map approximately to the saved version; stale previews and not-yet-created files are rejected.

### Shared ReleaseDir deployment

From the CLI project directory, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/publish_release.ps1 -Rid win-x64` to publish both applications into the sibling ReleaseDir. Windows PowerShell 5.1+ and the .NET 8 SDK are required; Python is not needed for automatic Windows releases. The Windows legacy Release build invokes the PowerShell script automatically when release.cmd exists; the Python script remains available for manual cross-platform publishing; nested publish builds disable that hook. Use a clean ReleaseDir when changing architecture or removing obsolete files; existing unrelated files are preserved. Startup exceptions caught by the GUI are logged to the KSPLocalizer folder under LocalApplicationData (startup-error.log); Windows also displays a native error dialog. Failures before managed entry point execution cannot be caught there; run `dotnet KSPLocalizer.GUI.dll` from a terminal to diagnose those failures.
