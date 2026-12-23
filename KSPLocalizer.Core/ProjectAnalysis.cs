using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.MSBuild;

namespace KspLocalizer;

internal static class ProjectAnalysis
{
    internal static void Process(string root, LocalizationDatabase database)
    {
        if (KspCSLocalizer.ProjectPath != null && KspCSLocalizer.SolutionPath != null)
            throw new ArgumentException("Specify either --project or --solution, not both.");
        if (KspCSLocalizer.References.Count != 0 || KspCSLocalizer.DiscoverReferences || CSharpLocalization.Defines.Length != 0)
            throw new ArgumentException("Project mode uses evaluated references and defines; do not combine with manual reference or define options.");
        if (!MSBuildLocator.IsRegistered) MSBuildLocator.RegisterDefaults();
        Run(root, database).GetAwaiter().GetResult();
    }

    private static async Task Run(string root, LocalizationDatabase database)
    {
        var properties = new Dictionary<string, string> { ["Configuration"] = KspCSLocalizer.Configuration };
        if (KspCSLocalizer.Framework != null) properties["TargetFramework"] = KspCSLocalizer.Framework;
        using var workspace = MSBuildWorkspace.Create(properties);
        var failures = new System.Collections.Concurrent.ConcurrentQueue<string>();
        workspace.WorkspaceFailed += (_, e) => {
            EngineIO.Out.WriteLine($"MSBuild {e.Diagnostic.Kind}: {e.Diagnostic.Message}");
            if (e.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure) failures.Enqueue(e.Diagnostic.Message);
        };
        IEnumerable<Project> projects;
        if (KspCSLocalizer.ProjectPath is string projectPath)
            projects = new[] { await workspace.OpenProjectAsync(Path.GetFullPath(projectPath)) };
        else
            projects = (await workspace.OpenSolutionAsync(Path.GetFullPath(KspCSLocalizer.SolutionPath!))).Projects;
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var plans = new Dictionary<string, (string Before, string After)>(comparer);
        var selected = projects.Where(p => p.Language == LanguageNames.CSharp).ToArray();
        foreach (var project in selected)
        {
            if (await project.GetCompilationAsync() is not CSharpCompilation compilation)
                throw new InvalidDataException($"Cannot compile project {project.Name}");
            foreach (var document in project.Documents)
            {
                OperationProgress.Check("Processing " + document.Name);
                if (document.FilePath is not string file || !File.Exists(file)) continue;
                file = Path.GetFullPath(file);
                string relative = Path.GetRelativePath(root, file);
                if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar) || FileSelection.IsExcluded(root, file)) continue;
                var tree = await document.GetSyntaxTreeAsync();
                if (tree == null || !compilation.ContainsSyntaxTree(tree)) continue;
                string source = File.ReadAllText(file);
                if (tree.GetText().ToString() != source) throw new IOException($"Source changed during analysis: {file}");
                string updated = CSharpLocalization.Rewrite(file, source, database, compilation.GetSemanticModel(tree));
                if (plans.TryGetValue(file, out var previous) && previous != (source, updated))
                    throw new InvalidDataException($"Conflicting project configurations for shared source: {file}");
                plans[file] = (source, updated);
            }
        }
        if (KspCSLocalizer.ValidateSemantic)
        {
            var originalSolution = workspace.CurrentSolution;
            var updatedSolution = originalSolution;
            foreach (var project in originalSolution.Projects)
            foreach (var document in project.Documents)
                if (document.FilePath is string file && plans.TryGetValue(Path.GetFullPath(file), out var plan) && plan.Before != plan.After)
                    updatedSolution = updatedSolution.WithDocumentText(document.Id, Microsoft.CodeAnalysis.Text.SourceText.From(plan.After));
            foreach (var project in originalSolution.Projects.Where(p => p.Language == LanguageNames.CSharp))
            {
                var before = await project.GetCompilationAsync();
                var after = await updatedSolution.GetProject(project.Id)!.GetCompilationAsync();
                if (before == null || after == null) throw new InvalidDataException($"Cannot validate project {project.Name}");
                SemanticValidation.CheckDiagnostics(before, after, project.Name);
            }
        }
        if (!failures.IsEmpty) throw new InvalidDataException("MSBuild workspace failed: " + string.Join("; ", failures));
        foreach (var plan in plans.Where(p => p.Value.Before != p.Value.After))
            BackupManager.SaveText(plan.Key, plan.Value.Before, plan.Value.After);
        EngineIO.Out.WriteLine($"Evaluated {plans.Count} project source files; modified {plans.Count(p => p.Value.Before != p.Value.After)}.");
    }
}
