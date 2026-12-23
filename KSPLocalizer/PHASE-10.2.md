# Phase 10.2 — Avalonia desktop shell

Add the sibling `KSPLocalizer.GUI/KSPLocalizer.GUI.csproj` to the existing solution. The archive does not contain the user's solution file. The GUI references Core directly, not the CLI, so building it alone does not invoke legacy CLI packaging. Avalonia Desktop and Fluent theme 11.3.0 are new dependencies. The application targets .NET 8 and uses code-built controls, without XAML tooling or an MVVM dependency at this stage.

From the repository root:

```
dotnet build KSPLocalizer.GUI/KSPLocalizer.GUI.csproj -c Release
dotnet run --project KSPLocalizer.GUI/KSPLocalizer.GUI.csproj -c Release
```

Smoke test: confirm window title, overview lists ten core commands, all eleven navigation pages display their own heading and phase, theme selector switches light/dark/system, resizing works, File > Exit closes the application. No source files should be changed by the GUI. Project selection and persistence are Phase 10.3; operation controls are later phases. No localization execution is exposed in this shell. GUI packaging and platform tests remain later work.

Run existing tests from the repository root:

```
dotnet test KSPLocalizer/Tests/KSPLocalizer.Tests.csproj -c Release -p:SkipLegacyRelease=true
```

Expected unchanged count: 110 (reported passing for Phase 10.1). No new automated tests in this shell phase. Build and runtime verification require a .NET SDK and desktop environment.
