# Phase 6 — ConfigNode parsing

Source-span parser shared by CFG rewriting, localization loading, reference scanning and incremental output insertion. Context rules restrict stock display fields; science results are recognized by RESULTS under EXPERIMENT_DEFINITION, including custom bodies. Existing INI include/exclude rules remain available. Edit/create operators are supported; deletion and copy operations are skipped conservatively. Values containing substitutions or braces are skipped. Existing localization files are not rewritten except for targeted English output insertion.

Manual regression checks (not executed):
- PART title with inline comment: only value changes; comment and whitespace remain.
- MODULE default = LiquidFuel: unchanged; EXPERIMENT_DEFINITION/RESULTS default and custom body results: localized.
- @PART[foo]:NEEDS[Bar] with @title and %description: localized; !title and $title unchanged.
- Nested nodes and repeated values: preserved; malformed source CFG skipped.
- Existing English and foreign-language blocks in same file: only English additions inserted; translations untouched.
- Run twice: existing keys retained; dry run makes no writes; revert restores original bytes.

Limitations: line-oriented values, no complete ModuleManager grammar or evaluation; ambiguous inline braces and unusual comment syntax are not fully supported. Multiple English blocks can be read but not used as an incremental output target. No SDK available for compilation/runtime tests.
