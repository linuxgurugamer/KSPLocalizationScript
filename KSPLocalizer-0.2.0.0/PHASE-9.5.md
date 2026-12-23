# Phase 9.5 — C# localization directives and context

Trailing single-line comments on the starting line of an eligible expression:

- `LOC_COMMENT text`: translator note.
- `LOC_CONTEXT text`: opt into deduplication by exact English text and context.
- `LOC_GROUP text`: organizational label; does not affect key identity.
- `LOC_IGNORE`: skip localization on this line, even with a force directive.
- `LOC_KEY key`, `LOCALIZE`, `NO_LOCALIZATION`: existing behavior.

Combine directives with ` | `, e.g. `// LOC_CONTEXT Door | LOC_COMMENT Door state | LOC_GROUP UI`.
Use one eligible expression per line when specifying metadata or explicit keys. Metadata alone does not force localization. Context conflicts on explicit keys abort the operation. Context-free strings retain the original deduplication behavior. Context matching is ordinal and case-sensitive.

Metadata is stored in `Localization/localization-metadata.json` (or the selected output directory), staged in the same transaction as source and dictionary changes. Keep it with the dictionaries. CSV/TSV/JSON translator exports include notes, groups and context in the existing Context column alongside source references. Imports do not modify metadata. No KSP runtime config changes are required.

Limitations: directives apply to newly localized C# expressions, not CFG or previously rewritten expressions. Existing metadata can be edited in the sidecar; notes/groups accumulate, and orphan rows are ignored on load. No automatic semantic context inference or per-expression inline ignore. Multiple directives use the explicit separator above. Six unit tests added; compilation and execution pending.
