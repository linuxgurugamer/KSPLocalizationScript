# Changelog

## 0.3.0.0 — Desktop release preparation

- Shared localization engine and Avalonia desktop application alongside the CLI.
- Project profiles, recent projects, theme and window settings.
- Scan, localize, update, delocalize, validation and semantic analysis interfaces.
- Structured file previews, unified patches and before/after views.
- Translation editor, exchange formats, history and memory suggestions.
- Visual rules editor and managed backup history/restoration.
- Live logs, cooperative cancellation and transaction safety.
- Headless GUI tests and framework-dependent packaging for six platform targets.
- Desktop user guide, release checklist and updated version metadata.

Phase 10.11 tests were reported successful by the developer. Release binaries and platform runtime acceptance remain to be verified. See historical PHASE documents for implementation details.

### Release deployment fix (0.3.0.0)
- Publish both applications and their native dependencies before invoking the legacy release script.
- Validate GUI dependencies before packaging; log startup exceptions and show a native Windows error dialog.

- Windows automatic release publishing uses PowerShell instead of Python; manual Python packaging remains available.
