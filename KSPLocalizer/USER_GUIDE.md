# KSPLocalizer User Guide

**Version 0.3.0.0 · Kerbal Space Program 1**

For desktop operation, see the [GUI User Guide](GUI_USER_GUIDE.md). This guide focuses on the CLI.

## Contents

1. [Introduction](#1-introduction)
2. [Installation](#2-installation)
3. [Quick start](#3-quick-start)
4. [Updating a localized mod](#4-updating-a-localized-mod)
5. [Controlling localization](#5-controlling-localization)
6. [Configuration and rules](#6-configuration-and-rules)
7. [C# analysis](#7-c-analysis)
8. [Previewing changes and backups](#8-previewing-changes-and-backups)
9. [Translator workflow](#9-translator-workflow)
10. [Translation history and memory](#10-translation-history-and-memory)
11. [Command reference](#11-command-reference)
12. [Option reference](#12-option-reference)
13. [Troubleshooting](#13-troubleshooting)
14. [Testing and distribution](#14-testing-and-distribution)
15. [Reverse localization](#15-reverse-localization)

## 1. Introduction

KSPLocalizer is a command-line utility for converting hard-coded, user-visible text in KSP 1 mods into localization keys. It processes C# source and KSP CFG files, generates English dictionaries, preserves existing keys and translations, and provides translation exchange tools.

It does not translate English automatically, modify compiled mod DLLs, or run inside KSP. You must rebuild modified C# source and install the resulting mod and localization CFGs in KSP.

For example, a supported UI call such as:

```csharp
GUILayout.Button("Export Part");
```

can become a call equivalent to:

```csharp
GUILayout.Button(global::KSP.Localization.Localizer.Format("#MyMod_Export_Part"));
```

with a corresponding dictionary entry:

```cfg
Localization
{
    en-us
    {
        #MyMod_Export_Part = Export Part
    }
}
```

Key spelling in examples is illustrative; inspect the actual generated keys. KSPLocalizer deliberately skips unsupported or unsafe expressions. It is not a substitute for source review or in-game testing.

## 2. Installation

### 2.1 Requirements for all platforms

Install the .NET 8 runtime for a published framework-dependent build, or the .NET 8 SDK to build from source and use evaluated MSBuild analysis. The SDK includes the runtime. Download installers from the [official .NET 8 download page](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). Choose the architecture of your operating system and installed .NET host.

Keep the entire published directory together, including DLLs, JSON runtime files, rule profiles and MSBuild host files. Do not copy only the executable. Use `dotnet KSPLocalizer.dll` for portable invocation rather than assuming an executable built for another OS will run.

Windows regression tests passed on the Phase 9.9 baseline. Linux is included in the CI configuration, but successful execution has not been confirmed. macOS instructions are provided for the portable .NET build; macOS is not currently included in the CI matrix and has not been verified.

### 2.2 Windows (Command Prompt and PowerShell)

1. Install the Windows .NET 8 runtime or SDK (x64 for most PCs, Arm64 for native ARM Windows).
2. Extract the published ZIP to a folder such as `C:\Tools\KSPLocalizer`.
3. Open your preferred shell: search the Start menu for **Command Prompt** (`cmd.exe`) or **PowerShell**. Use the matching commands below.

**PowerShell:**

```powershell
dotnet --list-runtimes
Set-Location 'C:\Tools\KSPLocalizer'
dotnet KSPLocalizer.dll --version
dotnet KSPLocalizer.dll --help
```

Look for `Microsoft.NETCore.App 8.0.x` in the runtime list. If `dotnet` is not recognized, reopen PowerShell after installation and check `Get-Command dotnet`. If a Windows apphost is included, `.\KSPLocalizer.exe --help` is another option.

**Command Prompt (cmd.exe):**

```cmd
dotnet --list-runtimes
cd /d "C:\Tools\KSPLocalizer"
dotnet KSPLocalizer.dll --version
dotnet KSPLocalizer.dll --help
```

`cd /d` changes both drive and directory. If `dotnet` is not recognized, reopen Command Prompt and run `where dotnet`. If a Windows apphost is included, `KSPLocalizer.exe --help` also works from its directory.

### 2.3 macOS (Terminal, zsh)

1. Open Apple menu > About This Mac to identify Apple Silicon (Arm64) or Intel (x64). Install the matching macOS .NET 8 runtime or SDK from the official download page.
2. Extract the published archive using Finder, and move the extracted application files to `~/Tools/KSPLocalizer`.
3. Open Terminal and run:

```bash
uname -m
dotnet --list-runtimes
cd "$HOME/Tools/KSPLocalizer"
dotnet KSPLocalizer.dll --version
dotnet KSPLocalizer.dll --help
```

`arm64` indicates Apple Silicon and `x86_64` indicates Intel (or an Intel-translated shell). Prefer native Arm64 .NET on Apple Silicon. If `dotnet` is not found, reopen Terminal and check `command -v dotnet`. If macOS blocks a downloaded executable, verify its origin and use the trusted .NET host to launch the DLL; do not disable system security protections.

### 2.4 Linux (Terminal, Bash)

1. Install .NET 8 using the instructions for your distribution in the [Microsoft Linux installation guide](https://learn.microsoft.com/en-us/dotnet/core/install/linux). On Ubuntu or Debian with an appropriate package repository configured, for example:

```bash
sudo apt update
sudo apt install dotnet-sdk-8.0
```

For runtime-only use, the package is typically `dotnet-runtime-8.0`. Package availability depends on distribution and release; follow the distribution-specific repository setup if the package is unavailable.

2. Extract the published ZIP into `~/tools/KSPLocalizer`, keeping all files together.
3. Verify installation:

```bash
uname -m
dotnet --list-runtimes
cd "$HOME/tools/KSPLocalizer"
dotnet KSPLocalizer.dll --version
dotnet KSPLocalizer.dll --help
```

Use the correct x64 or Arm64 runtime. If a native apphost is present, it must match Linux and your architecture; the DLL invocation does not require executable permission on the DLL. Do not run localization with `sudo`; use a source tree writable by your normal account.

### 2.5 Build from source (all three platforms)

Install the .NET 8 SDK, extract the source archive, and open a terminal in the directory containing `KSPLocalizer.csproj`. These commands work in Command Prompt, PowerShell, zsh and Bash:

```text
dotnet --list-sdks
dotnet restore KSPLocalizer.csproj
dotnet build KSPLocalizer.csproj -c Release
dotnet publish KSPLocalizer.csproj -c Release --self-contained false -o publish
dotnet publish/KSPLocalizer.dll --version
```

Use the complete `publish` directory. For direct source execution, substitute `dotnet run --project KSPLocalizer.csproj --` for `dotnet KSPLocalizer.dll` while in the project directory.

### 2.6 Reading the examples

Examples using `$root` and `$loc` work in PowerShell, zsh and Bash. Command Prompt equivalents use `%root%` and `%loc%` instead and are provided alongside them. Commands without shell-specific variables generally work in all four shells. Set the variables as shown in section 3. Run them from the published application directory, or supply an absolute path to `KSPLocalizer.dll`. Keep paths containing spaces in double quotes. Relative report, patch and exchange file paths should be checked against your current working directory; use absolute paths when in doubt.

**Windows shell syntax reference**

| Task | Command Prompt | PowerShell |
|---|---|---|
| Set variable | `set "root=D:\MyMod"` | `$root = 'D:\MyMod'` |
| Read variable | `echo %root%` | `echo $root` |
| Change drive and directory | `cd /d "D:\MyMod"` | `Set-Location 'D:\MyMod'` |
| Find .NET | `where dotnet` | `Get-Command dotnet` |
| Last program exit code | `echo %ERRORLEVEL%` | `$LASTEXITCODE` |
| Run local executable | `KSPLocalizer.exe` | `.\KSPLocalizer.exe` |
| Line continuation | `^` | Backtick |

Use double quotes around paths in Command Prompt; single quotes are not quoting delimiters there. The examples use single-line commands to avoid shell-specific continuation syntax. Check the exit code immediately after the command of interest. Variables set in one terminal session do not automatically transfer to another.

## 3. Quick start

### Step 1 — Prepare a clean working copy

Commit existing changes in Git or make a separate copy of the mod. Choose the source root containing the C# and CFG files to process, a unique prefix, and a dictionary destination under the mod's distributable GameData tree. Never put runtime dictionaries in PluginData.

Choose the setup for your operating system and adjust the paths to your own repository. Keep the same terminal session for subsequent examples.

**Windows (PowerShell):**

```powershell
$root = 'D:\github\KSP-1-Mods\PartSculptor'
$loc = Join-Path $root 'GameData\PartSculptor\Localization'
```

**Windows (Command Prompt):**

```cmd
set "root=D:\github\KSP-1-Mods\PartSculptor"
set "loc=%root%\GameData\PartSculptor\Localization"
```

**macOS (zsh):**

```bash
root="$HOME/Projects/PartSculptor"
loc="$root/GameData/PartSculptor/Localization"
```

**Linux (Bash):**

```bash
root="$HOME/projects/PartSculptor"
loc="$root/GameData/PartSculptor/Localization"
```

The following preview, apply and validate commands have separate Command Prompt examples; the shared examples work in PowerShell, zsh and Bash. On macOS and Linux, match the actual capitalization of directory names, particularly on case-sensitive filesystems.

### Step 2 — Preview

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll scan "$root" --prefix=PartSculptor --outdir="$loc" --diff --summary
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll scan "%root%" --prefix=PartSculptor --outdir="%loc%" --diff --summary
```

`scan` plans changes without committing them. Inspect the proposed replacements, dictionary entries and warnings. If necessary, narrow the scan or add exclusion rules and repeat.

### Step 3 — Apply localization

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll localize "$root" --prefix=PartSculptor --outdir="$loc"
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll localize "%root%" --prefix=PartSculptor --outdir="%loc%"
```

The tool rewrites eligible source files and creates or updates localization dictionaries. The default destination without `--outdir` is `<root>/Localization`. Relative output paths are resolved from the current working directory, so absolute paths are recommended.

### Step 4 — Validate and review

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll validate "$root" --prefix=PartSculptor --outdir="$loc"
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll validate "%root%" --prefix=PartSculptor --outdir="%loc%"
```

Review Git differences, compile the mod and test it in KSP. Validation checks localization definitions, references and placeholders; it does not establish that every visible string has been extracted or that KSP will render every string correctly.

### Generated files

| File | Purpose |
|---|---|
| `en-us.cfg` | English runtime dictionary |
| `en-us.csv` | English key/text listing |
| `en-us-cs.cfg`, `en-us-cfg.cfg` | Separate dictionaries when using `--separatepartscfg` |
| `de-de.cfg` (example) | Imported target-language dictionary |
| `localization-metadata.json` | Optional context, comments and groups |
| `translation-history.json` | Imported translation revisions |
| `.ksplocalizer/backups/` under source root | Managed transaction history |

Only runtime CFGs need to ship with the mod. Retain the CSV and JSON sidecars in your development repository. Not all files are created on every run.

## 4. Updating a localized mod

After adding UI text or new parts, use the same prefix, output directory and output layout as the original run:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll update "$root" --prefix=PartSculptor --outdir="$loc" --dry-run --diff
dotnet KSPLocalizer.dll update "$root" --prefix=PartSculptor --outdir="$loc"
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll update "%root%" --prefix=PartSculptor --outdir="%loc%" --dry-run --diff
dotnet KSPLocalizer.dll update "%root%" --prefix=PartSculptor --outdir="%loc%"
```

Existing keys and translations are preserved; new eligible strings receive keys. Identical English strings normally share a key unless context separates them. Existing output files also trigger incremental handling during ordinary localization. Do not mix combined and split English dictionary layouts. Do not delete the English dictionary to force regeneration: existing source references may then become unresolved.

When changing the English wording of an already localized string, edit its dictionary entry deliberately rather than replacing the source key with a new hard-coded literal. Review affected translations afterward.

### Recover missing localization keys

If an existing English dictionary has been deleted, replaced or incompletely merged, already localized source may refer to undefined keys. For example:

```text
WARNING: Missing #PartSculptor_ModulePartSculptor_ApplyNumericFaceTilt: PartSculptor.cs:3642
```

Normal `localize`, `update` and `scan` operations continue despite missing keys belonging to the selected prefix. Missing keys are reserved to prevent accidental reuse, and unresolved references are reported after processing. `validate` treats missing keys and referenced, unreviewed recovery placeholders as errors. Duplicate or malformed dictionaries and translation placeholder mismatches can still block processing.

First try restoring the original English entries from Git or an earlier backup. If unavailable, preview optional recovery:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll update "$root" --prefix=PartSculptor --outdir="$loc" --recover-missing --dry-run --diff
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll update "%root%" --prefix=PartSculptor --outdir="%loc%" --recover-missing --dry-run --diff
```

Remove `--dry-run` to commit the recovery. Generated English values begin with `[TODO: recover original English]` and contain text inferred from the key, not the original wording. Review each entry, restore the intended text and any `<<1>>`-style formatting placeholders, and remove the marker. Then run `validate` again. Existing translations are not automatically repaired. Recovery is backed up like other modifications; it is not available for translation import/export or delocalization.

Use `--report-file=MissingKeys.json` with a preview to retain recorded missing-key decisions and source locations. A successful update does not mean every key has been resolved.

## 5. Controlling localization

### C# directives

Place trailing directives on the same line where the candidate expression begins. Use one eligible expression per line for explicit keys or metadata.

```csharp
GUILayout.Label("Internal diagnostic"); // LOC_IGNORE
MyUI.ShowMessage("Export complete"); // LOCALIZE
GUILayout.Button("Export Part"); // LOC_KEY PartSculptor_ExportPart
GUILayout.Button("Open"); // LOC_CONTEXT FileAction | LOC_COMMENT Opens a saved file | LOC_GROUP FileManagement
```

| Directive | Effect |
|---|---|
| `LOC_IGNORE` / `NO_LOCALIZATION` | Skip candidates starting on this line |
| `LOCALIZE` | Opt an eligible direct argument into processing |
| `LOC_KEY key` | Supply an explicit key |
| `LOC_CONTEXT text` | Distinguish meanings of identical English text |
| `LOC_COMMENT text` | Add a translator note |
| `LOC_GROUP text` | Add an organizational label |

Combine directives using ` | `. Metadata alone does not force extraction. Safety checks and exclusion rules still apply. Directives are for newly localized C# expressions, not CFG files or already rewritten calls.

To exclude a block:

```csharp
#region NO_LOCALIZATION
GUILayout.Label("Developer-only text");
#endregion
```

Use context for ambiguous words, for example `Open` as a door state versus a file action. Context matching is exact and case-sensitive. Groups and comments do not create distinct key identities.

### Limit the scan

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll scan "$root" --csonly --excludedir=Tests --excludedir=Examples
dotnet KSPLocalizer.dll scan "$root" --cfgonly
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll scan "%root%" --csonly --excludedir=Tests --excludedir=Examples
dotnet KSPLocalizer.dll scan "%root%" --cfgonly
```

Do not combine `--csonly` and `--cfgonly`. Common build and repository directories such as `bin`, `obj`, `.git`, `.vs`, `.ksplocalizer` and `Localization` are excluded from ordinary source processing.

## 6. Configuration and rules

The optional `localization.ini` next to the application is loaded automatically. An additional INI can be loaded with `--inifile=PATH`. For predictable results, keep settings consistent and avoid conflicting defaults.

Example project INI:

```ini
prefix=PartSculptor
maxkeylength=40
numerictags=false
separatepartscfg=false

[exclude]
dir=Tests
dir=Examples

[CSharp.IncludeMethods]
ClickThruBlocker.GUIWindow:3
ClickThruBlocker.GUILayoutWindow:3

[CFG.IncludeFields]
ORGANIZERSUBCATEGORY.Label
```

Use it with `--inifile=PartSculptor.ini`. Legacy `[include]` and `[exclude]` sections accept string patterns and `file=` patterns; `[exclude]` also accepts `dir=`. `[experimentplanets]` supplies celestial body names for experiment processing. Legacy pattern interpretation differs from the newer rule sections.

For custom extraction rules, create a separate profile:

```ini
[CSharp.IncludeMethods]
MyUI.ShowMessage:0

[CSharp.ExcludeMethods]
GUILayout.Label:0

[CSharp.Attributes]
MyDisplay.caption

[CFG.IncludeFields]
MY_SETTINGS.displayTitle
PART.MODULE.SUBTYPE.title

[CFG.ExcludeFields]
PART.manufacturer
```

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll scan "$root" --rules=MyRules.ini --diff
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll scan "%root%" --rules=MyRules.ini --diff
```

Method argument indexes are zero-based. `Type.Method:*` matches all direct arguments; `Type.ctor:0` matches a constructor argument. Attribute rules use `AttributeName.member` or a positional index. CFG rules use normalized node paths. New rules support anchored wildcard patterns (`*`, `?`) and `regex=` patterns. Exclusions take precedence over inclusions. Built-in profiles under `Rules/` are examples and are not automatically enabled. Verify custom rules against actual signatures and runtime behavior.

## 7. C# analysis

Default syntax-based extraction handles common KSP and Unity UI calls and selected attributes. Semantic analysis provides additional type and method information.

### Lightweight semantic analysis

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll scan "$root" --semantic --discover-references --validate-semantic --diff
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll scan "%root%" --semantic --discover-references --validate-semantic --diff
```

Use repeatable `--reference=PATH` for additional DLLs, and `--defines=SYMBOL1,SYMBOL2` for conditional compilation symbols. Reference discovery is not a replacement for full project evaluation.

### Evaluated project analysis

Adjust the project path below to match your repository. On macOS and Linux, Windows drive-letter references in project files must be replaced or overridden with valid local KSP/Unity assembly paths before evaluated analysis can succeed.

Restore the target mod's project and ensure its KSP/Unity references resolve. Then use:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll scan "$root" --project="$root/PartSculptor/PartSculptor.csproj" --configuration=Release --validate-semantic --diff
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll scan "%root%" --project="%root%/PartSculptor/PartSculptor.csproj" --configuration=Release --validate-semantic --diff
```

Alternatively use `--solution=PATH`; use `--framework=TFM` to select a target framework where needed. Do not supply both project and solution. The required SDKs, reference assemblies and project dependencies must be installed.

Semantic validation checks introduced compilation diagnostics and supported binding changes. It is not a guarantee of behavioral equivalence. Review formatted strings, interpolation, concatenation, custom wrappers and attributes carefully. Unsupported expressions may be left unchanged to avoid breaking code.

## 8. Previewing changes and backups

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll scan "$root" --prefix=PartSculptor --outdir="$loc" --diff --verbose --summary --diff-file=localization.patch --report-file=localization-report.json
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll scan "%root%" --prefix=PartSculptor --outdir="%loc%" --diff --verbose --summary --diff-file=localization.patch --report-file=localization-report.json
```

`--diff` prints unified differences, `--verbose` prints recorded decisions, and `--summary` prints statistics. `--diagnostics=json` emits the planned changes as JSON. `--quiet` suppresses ordinary console output.

Explicit patch and report files can be created during dry runs. Their parent directories must exist and destinations must not already exist or collide with planned source changes. Reports describe plans, not proof of a successful commit. Diffs use whole-file hunks and are limited to supported UTF-8 files within the root. Not every skipped expression has a verbose explanation.

To undo the latest managed transaction:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll revert "$root"
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll revert "%root%"
```

Revert checks for conflicting edits and missing or damaged backups. It may refuse to overwrite files changed since the transaction. Review and preserve those changes rather than deleting backup data. Successive reverts restore successive managed transactions.

To remove managed backup history after you are satisfied:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll clean "$root"
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll clean "%root%"
```

**Warning:** cleaning removes managed undo history. It does not restore files. Legacy `.bak` files are left untouched. Keep independent Git commits or backups.

## 9. Translator workflow

### Export

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll export "$root" --outdir="$loc" --language=de-de --format=xliff --file=German.xlf
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll export "%root%" --outdir="%loc%" --language=de-de --format=xliff --file=German.xlf
```

| Format | Option | Import | Export |
|---|---|---|---|
| CSV | `csv` | Yes | Yes |
| TSV | `tsv` | Yes | Yes |
| JSON | `json` | Yes | Yes |
| XLIFF 1.2 | `xliff` or `xlf` | Yes | Yes |
| Gettext PO | `po` | Yes | Yes |
| Gettext template | `pot` | No | Yes |

Choose the format explicitly; the default is CSV. The target language defaults to `de-de`. Use lowercase KSP language identifiers such as `fr-fr`, `es-es` or `ja`. Exports refuse to overwrite existing files. Keep the original English text and localization keys unchanged.

### Translate

CSV, TSV and JSON use Key, English, Translation, Context and Status fields. Edit the Translation field. Context contains translator notes and source references. In PO, edit `msgstr`, retaining `msgctxt` (the key) and `msgid` (English). In XLIFF, edit the target, retaining the unit ID and source.

Preserve placeholders such as `<<1>>` and `<<2>>`. Their order may change to suit the target language, but the required placeholder identifiers must remain. Avoid raw line breaks, braces, NUL characters, `//` and leading/trailing whitespace in imported translations. Use literal `\n` where appropriate for KSP text. Blank translations do not erase existing values.

### Preview and import

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll import "$root" --outdir="$loc" --language=de-de --format=xliff --file=German.xlf --dry-run --diff
dotnet KSPLocalizer.dll import "$root" --outdir="$loc" --language=de-de --format=xliff --file=German.xlf
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll import "%root%" --outdir="%loc%" --language=de-de --format=xliff --file=German.xlf --dry-run --diff
dotnet KSPLocalizer.dll import "%root%" --outdir="%loc%" --language=de-de --format=xliff --file=German.xlf
```

Unknown or duplicate keys, changed English text, unsafe CFG text and placeholder mismatches are rejected. XLIFF language declarations and PO language headers (when present) are checked. CSV, TSV and JSON do not independently verify the target language. PO plurals and XLIFF inline markup are unsupported.

### Check completeness

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll report "$root" --outdir="$loc" --language=de-de
dotnet KSPLocalizer.dll report "$root" --outdir="$loc" --language=de-de --strict
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll report "%root%" --outdir="%loc%" --language=de-de
dotnet KSPLocalizer.dll report "%root%" --outdir="%loc%" --language=de-de --strict
```

Strict mode fails if missing or outdated entries remain. Unverified translations count as present. Obsolete entries are reported but not automatically removed.

## 10. Translation history and memory

Translation history records imported English text, context, translation, language and timestamp. It is saved transactionally alongside dictionaries. Existing translations without matching history are unverified; history is not retroactively invented.

| Status | Meaning |
|---|---|
| Translated | Current recorded translation |
| Missing | No translation |
| Outdated | Recorded English or context changed |
| Unverified | Existing translation without matching history |
| Suggested | Candidate from translation memory |
| Obsolete | Target key absent from English dictionary |

Enable translation memory on export:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll export "$root" --outdir="$loc" --language=de-de --format=po --file=German-review.po --reuse-translations
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll export "%root%" --outdir="%loc%" --language=de-de --format=po --file=German-review.po --reuse-translations
```

Suggestions require exact language, English and context matches and agreement among historical translations. They are not automatically installed. Review outdated and suggested entries, then approve them by setting Status to `Translated` in CSV/TSV/JSON, removing the `fuzzy` flag in PO, or setting XLIFF target state to `translated`. Unapproved review entries are skipped on import. Keep history and metadata files under version control.

## 11. Command reference

Syntax: `dotnet KSPLocalizer.dll <command> <root> [options]`

| Command | Purpose |
|---|---|
| `scan` | Preview localization |
| `localize` | Apply localization |
| `update` | Incrementally localize new text |
| `delocalize` | Reconstruct hard-coded text from existing dictionaries |
| `validate` | Check existing localization |
| `report` | Report translation status |
| `export` | Produce translator exchange file |
| `import` | Apply reviewed translations |
| `revert` | Undo latest managed transaction |
| `clean` | Remove managed backup history |

Legacy root-first syntax is supported, including `--update`, `--validate`, `--revert` and `--cleanbak`. Prefer explicit commands for new scripts. Use `--help`, `-?` or `<command> --help` for built-in help; `--version` prints the version. The parser accepts both `--prefix=MyMod` and `--prefix MyMod`.

Exit codes: 0 success; 1 operational or validation failure; 2 usage error. Some legacy validation paths differ. In automation, treat any nonzero exit code as failure.

## 12. Option reference

| Option | Purpose |
|---|---|
| `--prefix=NAME` | Key prefix (default `MyMod`) |
| `--outdir=PATH` | Dictionary destination (default root/Localization) |
| `--maxLength=N` | Maximum generated key text length setting (default 25) |
| `--numerictags[=N]` | Numeric keys, starting at 1 or supplied positive integer |
| `--separatepartscfg` | Split English C# and CFG dictionaries |
| `--csonly` | Process C# only |
| `--cfgonly` | Process CFG only |
| `--excludedir=DIR` | Exclude directory; repeatable |
| `--inifile=PATH` | Load additional INI settings |
| `--rules=PATH` | Load custom rule profile |
| `--semantic` | Enable lightweight semantic analysis |
| `--reference=DLL` | Add assembly reference; repeatable |
| `--defines=A,B` | Conditional compilation symbols |
| `--discover-references` | Discover project reference hints |
| `--validate-semantic` | Validate rewritten C# diagnostics and bindings |
| `--project=PATH` | Evaluate a project |
| `--solution=PATH` | Evaluate a solution |
| `--configuration=NAME` | MSBuild configuration |
| `--framework=TFM` | MSBuild target framework |
| `--dry-run` | Plan without committing changes |
| `--diff` | Print unified diff |
| `--diff-file=PATH` | Save patch |
| `--report-file=PATH` | Save JSON modification plan |
| `--diagnostics=json` | Emit JSON modification plan |
| `--verbose` | Print localization decisions |
| `--quiet` | Suppress ordinary output |
| `--summary` | Print modification statistics |
| `--language=CODE` | Target language for translation tools (default de-de); source dictionary for delocalize (default en-us) |
| `--format=FORMAT` | Exchange format (default csv) |
| `--file=PATH` | Exchange input/output file |
| `--strict` | Fail report on missing/outdated translations; abort delocalization if recognized items are skipped |
| `--recover-missing` | Generate marked English recovery placeholders during localization/update/scan |
| `--reuse-translations` | Suggest historical translations on export |

Options are shared by the command parser, but not all combinations are meaningful or accepted. Use preview options with modification-planning commands, not validate/report/revert/clean. Use one rule profile per invocation with this CLI version; combine profiles into one INI if necessary.

## 13. Troubleshooting

| Symptom | What to check |
|---|---|
| `dotnet` not found | Install .NET 8, reopen the terminal, and check PATH using `where dotnet` (Command Prompt), `Get-Command dotnet` (PowerShell) or `command -v dotnet` (macOS/Linux) |
| Wrong architecture or missing runtime | Check `dotnet --info` and `dotnet --list-runtimes`; install the matching .NET 8 runtime |
| Permission denied on macOS/Linux | Check source directory ownership and write permissions; launch the DLL with `dotnet` |
| Files not found on macOS/Linux | Check capitalization, forward slashes and quoted paths; Windows drive letters are not portable |
| Missing DLL or MSBuild host | Restore or republish; retain the full output directory |
| No strings extracted | Check scan root, exclusions, rules, directives and supported call patterns |
| Custom UI not localized | Add a method rule, use semantic analysis, or use `LOCALIZE` where eligible |
| `WARNING: Missing #...` during update | Restore original dictionary entries or use reviewed recovery as described in section 4 |
| Delocalize skips a reference | Check dictionary language, key, recovery marker and supported syntax; see section 15 |
| Missing key in KSP | Check exact key spelling and case, CFG braces, language node, installed GameData path and KSP.log |
| KSP shows literal `#tag` | Ensure dictionary loaded and the UI resolves the tag with `Localizer.Format` where needed |
| Duplicate key or invalid CFG | Resolve dictionary validation errors before updating or importing |
| English source changed | Re-export and review the translation against current English |
| Placeholder mismatch | Restore all required placeholder identifiers |
| Import skipped a translation | Check blank values, fuzzy/review flags or outdated/suggested status |
| Mixed output layouts | Retain one consistent English dictionary layout; reconcile manually before updating |
| Revert refuses changes | Preserve manual edits and inspect managed backup history |
| Patch/export destination exists | Choose a new filename or move the previous output |
| Semantic analysis fails | Restore target project, verify SDK, framework, KSP and Unity references |

## 14. Testing and distribution

After localization, review the source diff, validate dictionaries, rebuild the mod and install it into a test KSP 1.12.5 installation. Check part titles, descriptions, PAW fields/events, action names, windows, screen messages, placeholders, non-English characters and language selection. Inspect KSP.log and verify ModuleManager-patched configurations where relevant.

Distribute the rebuilt mod DLL and runtime localization CFGs under the mod's GameData directory. Do not distribute managed backups or translator history as runtime assets. Keep development metadata and exchange files separately.

The Phase 9.9 baseline passed all 102 automated regression tests in the developer's environment. The subsequent missing-key and delocalize changes add five tests (107 expected total); their execution has not yet been confirmed. Actual KSP runtime acceptance, Linux and macOS verification, and performance measurements have not been confirmed. Unsupported expressions, PO plurals, XLIFF inline markup and incomplete verbose diagnostics remain known limitations.


### Platform-specific testing and release packaging

From the source project directory, run the same regression command on Windows, macOS and Linux:

```text
dotnet test Tests/KSPLocalizer.Tests.csproj -c Release
```

Python 3 is required only for the optional benchmark and release scripts. On Windows (Command Prompt or PowerShell):

```text
py -3 scripts/benchmark.py bin/Release/net8.0/KSPLocalizer.dll --files 100 --runs 3
py -3 scripts/release.py --output release-candidate
```

On macOS (zsh) and Linux (Bash):

```bash
python3 scripts/benchmark.py bin/Release/net8.0/KSPLocalizer.dll --files 100 --runs 3
python3 scripts/release.py --output release-candidate
```

Build Release before benchmarking. Install Python 3 if the corresponding command is missing. The release script runs tests and packages a framework-dependent build; verify the resulting archive on each target platform rather than assuming a native apphost is portable.

## 15. Reverse localization

`delocalize` reconstructs hard-coded C# and CFG text using existing KSP localization dictionaries, including dictionaries produced by other tools. It does not require original backups and is not the same as `revert`, which restores exact original file contents from managed transactions.

### Preview and apply

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll delocalize "$root" --dry-run --diff --verbose
dotnet KSPLocalizer.dll delocalize "$root"
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll delocalize "%root%" --dry-run --diff --verbose
dotnet KSPLocalizer.dll delocalize "%root%"
```

All key prefixes are eligible by default. To restrict the operation to a mod's keys, supply an explicit prefix:

**PowerShell / macOS / Linux:**

```text
dotnet KSPLocalizer.dll delocalize "$root" --prefix=PartSculptor --dry-run --diff
```

**Command Prompt:**

```cmd
dotnet KSPLocalizer.dll delocalize "%root%" --prefix=PartSculptor --dry-run --diff
```

English (`en-us`) is the default dictionary language. Use `--language=de-de` to reconstruct German text instead. Dictionaries are discovered under the root and additional `--outdir` directory. Missing language entries, duplicate keys or malformed dictionaries require attention; there is no automatic English fallback for a missing selected-language entry.

### Supported transformations

Given `#MyMod_Export = Export Part`, the call `GUILayout.Button(Localizer.Format("#MyMod_Export"));` becomes `GUILayout.Button("Export Part");`. Fully qualified `KSP.Localization.Localizer.Format` and `global::KSP.Localization.Localizer.Format` are also recognized.

Given `#MyMod_Count = Selected <<1>> parts`:

```csharp
Localizer.Format("#MyMod_Count", count)
```

becomes:

```csharp
global::System.String.Format("Selected {0} parts", (object)(count))
```

Supported attribute fields include `KSPField` (`guiName`, `guiUnits`, `groupDisplayName`), `KSPEvent` (`guiName`, `groupDisplayName`), the first positional `KSPAction` argument, and `UI_Toggle` (`enabledText`, `disabledText`). CFG values consisting entirely of an eligible localization key are replaced when the resulting text is safe for CFG syntax. Localization dictionary files themselves are not rewritten.

### Safety and limitations

Use `--csonly`, `--cfgonly`, `--excludedir`, `--defines`, `--diff-file`, and `--report-file` to control or review processing. `--strict` aborts before committing if recognized items are skipped; it does not guarantee that every possible localization reference has been recognized.

Dynamic keys, nested calls that overlap planned changes, unsupported call syntax, repeated or reordered placeholders, grammatical formatting, unsafe CFG values and unreviewed recovery placeholders may remain unchanged. Inactive preprocessor branches are not processed. Only simple sequential numbered placeholders with matching arguments are reconstructed. C# and CFG syntax are checked, but semantic equivalence is not verified; `String.Format` can differ from KSP formatting. Semantic/project analysis is not supported for this command. Review the diff and rebuild and test the mod.

Dictionary files, metadata, history and localization imports are retained. No automatic cleanup of unused keys or imports is performed. To undo the committed operation, use `revert "$root"` (PowerShell, zsh or Bash) or `revert "%root%"` (Command Prompt) with the usual command prefix. Backups are stored under `$root/.ksplocalizer/backups/`, not the dictionary output directory.
