# Phase 7: configurable localization rules

Use `--rules=path/to/profile.ini` repeatedly, or add the same sections to the existing localization.ini. Profiles are opt-in and rules are additive. No new dependencies.

- `[CSharp.IncludeMethods]`, `[CSharp.ExcludeMethods]`: `Type.Method:0` (zero-based argument), `Type.Method:*` or `Type.Method` (all direct arguments). Constructors use `Type.ctor:0`. Receiver matching uses the final syntactic name, not semantic binding. Named arguments and unqualified calls are not supported.
- `[CSharp.Attributes]`, `[CSharp.ExcludeAttributes]`: `KSPField.guiName` or `KSPAction.0`. Attribute suffix is stripped before matching. Verify custom attributes actually resolve tags.
- `[CFG.IncludeFields]`, `[CFG.ExcludeFields]`: normalized full node path, e.g. `PART.MODULE.SUBTYPE.title`. Selectors and operators are removed. CFG matching is case insensitive; C# is case sensitive.
- Rules are anchored glob patterns (`*`, `?`), or explicit `regex=...` patterns with a 250ms timeout. Legacy INI patterns retain their previous interpretation.
- Safety checks, exclusion regions and legacy string exclusions remain mandatory. New exclusions win over includes and built-ins. `// NO_LOCALIZATION` skips direct candidates starting on that line; `// LOCALIZE` opts direct method/constructor arguments into processing, but cannot override exclusions or safety checks. Use a separate line for each candidate when precise control is needed. Arbitrary expressions and attributes cannot be forced by this directive.
- Profiles in Rules are examples, not automatically enabled. Custom method signatures and mod config fields must be verified by the user. No semantic overload resolution.

## Manual regression checks
1. Run a dry run with Custom.example.ini against a fixture containing MyUI.ShowMessage("Hello"), GUILayout.Label("Hello"), and GUILayout.Button("Hello"). Expect first and third to be eligible, second excluded.
2. Add `// NO_LOCALIZATION` to the button line; expect no replacement. Add `// LOCALIZE` to a direct custom member call; expect replacement unless excluded.
3. Include MY_SETTINGS.displayTitle and exclude PART.manufacturer; verify only the intended CFG fields change. Ensure `!title`, substitutions, identifiers and localization dictionaries remain untouched.
4. Load two profiles with opposing rules; exclusion wins regardless of order. Try an invalid regex; processing must fail before commit.
5. Run without profiles; existing built-in behavior should remain, except copy-node protection and explicit directives.

Not implemented: explicit key/translator-comment directives, context-sensitive deduplication, semantic binding, named argument matching, full automated tests. Build and runtime verification require .NET 8 and the external BuildProcessor.
