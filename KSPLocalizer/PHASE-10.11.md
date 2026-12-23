# Phase 10.11 — GUI regression tests and packaging

Version remains 0.2.0.0. The new sibling KSPLocalizer.GUI.Tests project references the actual GUI and uses Avalonia.Headless.XUnit 11.3.0. Tests cover navigation across all eleven pages, idle cancellation controls, and settings persistence/recent-project limits. Window tests use a temporary settings path rather than the user's profile. Existing core tests remain separate.

From the KSPLocalizer directory:

```powershell
dotnet test Tests/KSPLocalizer.Tests.csproj -c Release -p:SkipLegacyRelease=true
dotnet test ../KSPLocalizer.GUI.Tests/KSPLocalizer.GUI.Tests.csproj -c Release
python scripts/release_gui.py --rid win-x64 --output gui-release
```

The packaging script tests both projects by default; `--skip-tests` explicitly bypasses this. Supported RIDs: win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64. Packages are framework-dependent and require the .NET 8 runtime of the matching architecture. MSBuild project analysis may additionally require an installed SDK. Linux requires a graphical session and Avalonia native dependencies (including X11 and fontconfig). Extract the complete archive and launch KSPLocalizer.GUI.exe on Windows or ./KSPLocalizer.GUI on Linux/macOS. Unix tar archives preserve executable permissions. The script checks required published files and writes SHA-256 sidecars. Existing CLI release script is unchanged.

The GUI workflow tests and packages on Windows, Linux and macOS. Place KSPLocalizer/.github/workflows/gui.yml in the repository-root .github/workflows directory if KSPLocalizer is a subdirectory of the repository; the workflow expects the sibling project layout at checkout root. ARM Windows/Linux and Intel macOS packaging are selectable but not in the CI matrix. Packages are portable archives, not installers or signed/notarized macOS app bundles. Headless tests do not exercise native dialogs, real display rendering or end-to-end interactive operations. Native launch and platform testing remain necessary.
