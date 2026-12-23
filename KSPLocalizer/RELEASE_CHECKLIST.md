# 0.3.0.0 release checklist

Run from the KSPLocalizer directory with .NET 8 SDK and Python 3.9+ installed.

```sh
dotnet test Tests/KSPLocalizer.Tests.csproj -c Release -p:SkipLegacyRelease=true
dotnet test ../KSPLocalizer.GUI.Tests/KSPLocalizer.GUI.Tests.csproj -c Release
python scripts/release.py --output release-candidate
python scripts/release_gui.py --rid win-x64 --output gui-release
```

Repeat the GUI packaging command for linux-x64, osx-arm64, win-arm64, linux-arm64 and osx-x64 as appropriate. Do not use --skip-tests for final release unless the identical source has already passed both suites. Expected counts: 124 core/CLI and 3 GUI tests.

- [ ] Both test suites pass without warnings; CLI and GUI report 0.3.0.0.
- [ ] Verify published archives and SHA-256 sidecars; extract to clean directories.
- [ ] Launch CLI and GUI on each advertised OS/architecture; check native dependencies and dialogs.
- [ ] Exercise all eleven pages, settings persistence, preview/apply, validation, semantic analysis, translation exchange, rules, backup restore and cancellation on disposable projects.
- [ ] Rebuild and test localized mods in KSP 1, including placeholder formatting and language switching.
- [ ] Review dependency licenses and distribution notices; disclose unsigned macOS packages and runtime requirements.
- [ ] Install GUI workflow at repository-root .github/workflows/gui.yml and verify CI artifacts.
- [ ] Review release notes, publish only verified targets, and tag the tested source revision.

Source preparation is not binary release certification. Headless tests do not replace native runtime tests. See PHASE-9.9.md and PHASE-10.11.md for earlier acceptance requirements.
