# Phase 9.8 — initial advanced translation exchange

Adds XLIFF 1.2 and singular Gettext PO import/export, POT export, missing/obsolete key reporting and NUL rejection. Existing stale-English and placeholder checks apply to all imports. PO uses key as msgctxt; fuzzy entries are skipped. XLIFF uses key as trans-unit id. Context is exported as notes/comments. No automatic translation reuse or history yet. PO reader supports a conservative JSON-compatible quoted-string subset, not all Gettext escape sequences or plural entries. XLIFF inline elements are rejected. Target-language metadata is not yet checked on import. Tests added but not executed locally.

## 9.8.1–9.8.3
Successful explicit imports record source text, context, target language, translation and UTC timestamp in translation-history.json, staged with CFG edits. Existing translations without provenance are Unverified; strict reporting retains compatibility by counting these as present, but rejects outdated and missing entries. Source/context changes are detected on report/export; manual target edits are Unverified. History is not retroactively inferred.

Opt-in `export --reuse-translations` suggests exact English/context/language matches only when historical translations agree. Suggestions and outdated rows require review: change Status to Translated in CSV/TSV/JSON, clear fuzzy in PO, or change target state to translated in XLIFF. No automatic CFG changes. Historical conflicts suppress suggestions. No fuzzy matching.

XLIFF source/target language and declared PO target language are checked on import. PO without language metadata and CSV/TSV/JSON cannot verify language. Plural PO and inline XLIFF markup remain unsupported. Tests cover history, context, ambiguity, language mismatch and persistent stale reporting. Compilation/runtime verification pending.
