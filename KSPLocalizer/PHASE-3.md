# Phase 3: incremental localization and validation

Use `KSPLocalizer <root> --prefix=MyMod --update` to add new strings. Existing output also automatically selects update mode. Existing English keys are reserved and reused by exact text; numeric keys resume above the largest existing numeric suffix. Existing combined/split output layout is retained. Existing language files are not rewritten, except the English target and generated CSV. Unused keys are never removed.

`KSPLocalizer <root> --prefix=MyMod --validate` is read-only and returns exit code 1 for detected errors. It checks duplicate definitions, missing references in the configured prefix, unbalanced localization blocks, empty translations and placeholder sets; reports possible unused keys and language coverage. External keys are not reported missing. The reference scan is heuristic, not semantic; dynamic keys may appear unused. The reader supports conventional multiline localization nodes, not arbitrary inline or patched nodes. Output files must have a single conventional en-us block. Full parsing and transactions remain later phases.

Managed backups retain the first snapshot across updates. Revert can discard subsequent edits; clean backups only after committing changes to version control. Use version control before running. External output directories are not fully covered by root-based revert. CSV is a generated English index, not a translation import format.

## Manual regression checks (not executed here)
- Run on a copy of a mod; run again and verify existing keys and references stay unchanged.
- Add a new string; verify one new key and unchanged foreign-language files.
- Use numeric keys with gaps; verify next key exceeds existing maximum.
- Introduce a missing prefixed key or duplicate English definition; validate returns 1.
- Introduce a translated placeholder mismatch; validate returns 1.
- Verify validate does not create output directories or backups.
- Test combined and split English output layouts separately.
