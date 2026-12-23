# Phase 5 — Roslyn C# localization

The custom tokenizer has been removed. Microsoft.CodeAnalysis.CSharp 4.11.0 parses complete files; no KSP assembly references are required. Existing C# reference validation also uses Roslyn. Rewrites use source spans and fully qualified `global::KSP.Localization.Localizer.Format` calls, preserving unrelated text, comments, directives, and mixed line endings. Files with syntax errors are skipped; rewritten files are parsed again before staging.

Automatic localization is intentionally limited to direct positional string arguments of known Unity IMGUI and KSP display methods, GUIContent constructors, and selected KSP attributes. It does not use semantic binding: aliases, shadowed types, custom APIs, named arguments, concatenations, assignments, inactive preprocessor branches and unknown overloads are not reliably classified. Existing exclusion patterns and nested NO_LOCALIZATION regions remain supported. ATTRIBUTE_LOCALIZATION no longer authorizes arbitrary attribute strings: only the explicit attribute allowlist is used. Existing INI include-string behavior is not expanded in this phase. Attribute runtime support must be tested in KSP, particularly guiUnits and UI_Toggle. Strings with significant outer whitespace, tabs, carriage returns, literal backslash-n or // are skipped because the current CFG writer cannot safely round-trip all such values. Ordinary raw and verbatim literals are parsed; raw interpolated strings are skipped. Interpolation holes are individually formatted using C# interpolation to preserve formatting and alignment; custom interpolation handlers and side-effect-sensitive formatting are not guaranteed equivalent. Composite format strings are not converted to KSP placeholders in this phase. CFG parsing remains unchanged.

## Manual regression checks

Use a disposable mod with a unique prefix, run --dry-run first, then apply and inspect the diff. Build the mod and test in KSP.

| Input | Expected |
|---|---|
| `GUILayout.Button("Apply")` | Localizer.Format call |
| `GUILayout.Label($"Selected {count} parts")` | `Selected <<1>> parts` and one interpolated argument |
| `GUILayout.Label($"Mass: {mass:F2} t")` | One placeholder; F2 retained in argument |
| `GUILayout.Label("<color=red>Warning</color>")` | Whole rich text entry |
| `new GUIContent("Save", "Save changes")` | Both strings localized |
| `[KSPField(guiName = "Capacity")]` | Constant localization tag |
| `[KSPAction("Toggle lights")]` | Constant localization tag |
| `Debug.Log("Ready")`, `node.GetValue("name")` | Unchanged |
| `const string Name = "Internal";` | Unchanged |
| `GUILayout.Label(Localizer.Format("#Mod_Ready"))` | Unchanged |
| Nested regions inside NO_LOCALIZATION | Unchanged |
| Comments containing quoted strings | Unchanged |
| Malformed C# | Warning and no rewrite |
| Second run | No new keys or source edits |
| --validate | Existing literal references found, comments ignored |
| --revert | Original bytes restored |

Compilation and runtime tests were not executed: the SDK and external BuildProcessor are unavailable in the supplied environment. Version remains unchanged.
