# Phase 8
Legacy root-first invocation remains supported. New commands: scan (dry run), localize, update, validate, report, export, import, revert, clean. Translation exchange supports CSV, TSV and JSON with Key, English, Translation, Context and Status. Export refuses existing destinations. Import rejects stale English, duplicate/unknown keys, unsafe CFG text and mismatched placeholders; blank translations leave existing values alone. Import uses the existing transaction manager. Report --strict fails for missing translations. Context is derived from source references, not translator comments.

Examples:
```
KSPLocalizer export . --prefix=MyMod --language=de-de --file=de.csv
KSPLocalizer import . --prefix=MyMod --language=de-de --file=de.csv --dry-run
KSPLocalizer report . --prefix=MyMod --language=de-de --strict
```
Use --format=tsv or --format=json as needed. Keep the English column unchanged. Translation tools currently require the existing validation pass to succeed; repair existing errors first. CSV is raw translation data, not sanitized for spreadsheet formula execution; import into spreadsheets as text. No XLIFF/PO, semantic CLI parser migration, historical translation tracking or automated tests yet. Legacy Windows release hooks now require /p:RunLegacyRelease=true; standalone builds use the checked-in VersionInfo. Manual tests: export all formats, edit translation, dry-run then import, verify existing comments and other languages, revert, test stale English and missing placeholders, verify strict report exit status. Compilation not tested (SDK unavailable).
