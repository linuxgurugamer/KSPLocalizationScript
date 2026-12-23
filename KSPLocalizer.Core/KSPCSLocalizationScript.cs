using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
namespace KspLocalizer
{
    internal static class KspCSLocalizer
    {
        internal static bool Semantic;
        internal static string? ProjectPath, SolutionPath, Framework;
        internal static string Configuration = "Debug";
        internal static bool DiscoverReferences;
        internal static bool ValidateSemantic;
        internal static readonly List<string> References = new();
        internal const string LocalizationFolder = "Localization";
        internal const string CsvName = "en-us.csv";
        internal const string CfgName = "en-us.cfg";
        // ────────────────────────────────────────────────────────────────
        internal static void RestoreBackups(string root) => BackupManager.Restore(root);
        internal static void CleanBackups(string root) => BackupManager.Clean(root);

        internal static void ProcessAllFiles(string path, LocalizationDatabase keyMap)
        {
            if (ProjectPath != null || SolutionPath != null) { ProjectAnalysis.Process(path, keyMap); return; }
            var files = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                .Concat(KSPLocalizer.includeFiles.SelectMany(p => Directory.EnumerateFiles(path, p.Pattern, SearchOption.AllDirectories)))
                .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
                .OrderBy(f => f, StringComparer.Ordinal).ToList();
            files = files.Where(f => !FileSelection.IsExcluded(path, f)).ToList();
            CSharpCompilation? compilation = null;
            if (Semantic)
            {
                var references = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                    .Concat(References.Select(Path.GetFullPath)).Concat(DiscoverReferences ? ProjectReferences(path) : Array.Empty<string>()).Distinct().Select(p => MetadataReference.CreateFromFile(p));
                compilation = CSharpCompilation.Create("LocalizationAnalysis", files.Select(f => CSharpLocalization.Parse(File.ReadAllText(f), f)), references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            }
            var models = compilation == null ? null : compilation.SyntaxTrees.ToDictionary(t => t.FilePath, t => compilation.GetSemanticModel(t));
            int modified = 0;
            var rewrittenCompilation = compilation;
            foreach (var file in files)
            {
                OperationProgress.Check("Processing " + file);
                string source = File.ReadAllText(file);
                var model = models?.GetValueOrDefault(file);
                if (model != null && model.SyntaxTree.GetText().ToString() != source) throw new IOException($"Source changed during analysis: {file}");
                string updated = CSharpLocalization.Rewrite(file, source, keyMap, model);
                if (source == updated) continue;
                if (model != null && rewrittenCompilation != null)
                    rewrittenCompilation = rewrittenCompilation.ReplaceSyntaxTree(model.SyntaxTree, CSharpSyntaxTree.ParseText(updated, (CSharpParseOptions)model.SyntaxTree.Options, file));
                BackupManager.SaveText(file, source, updated);
                modified++;
                EngineIO.Out.WriteLine($"Planned update {file}");
            }
            if (ValidateSemantic && compilation != null && rewrittenCompilation != null)
            {
                SemanticValidation.CheckDiagnostics(compilation, rewrittenCompilation, "source analysis");
            }
            EngineIO.Out.WriteLine($"{files.Count} code files; modified {modified}; generated {keyMap.Count} unique keys.");
        }

        internal static IEnumerable<string> ProjectReferences(string root)
        {
            foreach (var project in Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories).Where(f => !FileSelection.IsExcluded(root, f)))
            {
                var document = System.Xml.Linq.XDocument.Load(project);
                foreach (var hint in document.Descendants().Where(e => e.Name.LocalName == "HintPath"))
                {
                    string value = hint.Value.Trim();
                    if (value.Contains('$')) continue;
                    string path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, value.Replace('\\', Path.DirectorySeparatorChar)));
                    if (File.Exists(path)) yield return path;
                    else EngineIO.Out.WriteLine($"WARNING: Missing project reference: {path}");
                }
            }
        }

        internal static bool ProcessFile(string path, LocalizationDatabase keyMap, SemanticModel? model = null)
        {
            string source = File.ReadAllText(path);
            if (model != null && model.SyntaxTree.GetText().ToString() != source) throw new IOException($"Source changed during analysis: {path}");
            string rewritten = CSharpLocalization.Rewrite(path, source, keyMap, model);
            if (source == rewritten) return false;
            BackupManager.SaveText(path, source, rewritten);
            EngineIO.Out.WriteLine($"Planned update {path}");
            return true;
        }
    }
}
