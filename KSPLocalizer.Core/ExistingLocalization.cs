using System.Text.RegularExpressions;
namespace KspLocalizer;

// Conservative line-based reader; full ConfigNode parsing is a later phase.
internal static class ExistingLocalization
{
    internal static readonly Regex Definition = new(@"^\s*#(?<key>[^\s=]+)\s*=\s*(?<text>.*)$");
    internal static readonly Regex Reference = new(@"#(?<key>[A-Za-z0-9_.-]+)");
    internal static readonly Regex Placeholder = new(@"<<([1-9][0-9]*)[^>]*>>");
    internal static readonly HashSet<string> Files = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    internal static int Errors;
    internal static void Error(string message) { Errors++; EngineIO.Error.WriteLine("ERROR: " + message); }
    internal static void Load(string root, string output, LocalizationDatabase db)
    {
        Files.Clear(); Errors = 0;
        var translations = new List<(string Language,string Key,string Text,string Path)>();
        foreach (var path in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Where(p => p.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
            .Concat(Directory.Exists(output) ? Directory.EnumerateFiles(output,"*",SearchOption.AllDirectories).Where(p => p.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)) : Array.Empty<string>())
            .Select(Path.GetFullPath).Distinct(Files.Comparer).OrderBy(x=>x,StringComparer.Ordinal))
        {
            OperationProgress.Check("Reading " + path);
            if (IsBackupOrBuild(root, path)) continue;
            var doc = ConfigDocument.Parse(File.ReadAllText(path));
            if (!doc.HasLocalization) continue;
            Files.Add(path);
            foreach (var error in doc.Errors) Error($"{path}: {error}");
            foreach (var language in doc.Languages)
            foreach (var value in language.Values.Where(v=>v.Field.StartsWith('#')))
            {
                string key = value.Field[1..];
                if (language.Name == "en-us") db.Load(key, value.Text.Replace("\\n", "\n"), path);
                else translations.Add((language.Name,key,value.Text,path));
            }
        }
        foreach(var group in translations.GroupBy(t=>t.Language))
        {
            var keys=new HashSet<string>(StringComparer.Ordinal);
            foreach(var t in group)
            {
                if(!keys.Add(t.Key)) Error($"Duplicate {t.Language} key #{t.Key}: {t.Path}");
                if(string.IsNullOrWhiteSpace(t.Text)) EngineIO.Out.WriteLine($"WARNING: Empty {t.Language} translation #{t.Key}");
                if(db.TryGet(t.Key,out var entry) && !Parameters(entry.Text).SetEquals(Parameters(t.Text))) Error($"Placeholder mismatch in {t.Language}: #{t.Key}");
            }
            EngineIO.Out.WriteLine($"{group.Key}: {db.Count(x=>keys.Contains(x.Key))}/{db.Count} existing English keys translated");
        }
    }
    internal static void ReportMissing(LocalizationDatabase db, bool recover)
    {
        foreach (var pair in db.Missing.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            if (db.TryGet(pair.Key, out _)) continue;
            foreach (var reference in pair.Value.OrderBy(x => x.FilePath, StringComparer.Ordinal).ThenBy(x => x.LineNumber))
            {
                EngineIO.Error.WriteLine($"WARNING: Missing #{pair.Key}: {reference.FilePath}:{reference.LineNumber}" + (recover ? " (recovery placeholder planned)" : ""));
                ModificationPreview.Note(reference.FilePath, reference.LineNumber, recover ? "missing key: recovery placeholder planned" : "missing key", pair.Key);
            }
            if (recover) db.RecoverMissing(pair.Key, pair.Value);
        }
    }
    private static bool IsBackupOrBuild(string root, string path) => Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(p => p is ".ksplocalizer" or ".git" or "bin" or "obj" or ".vs");
    private static HashSet<string> Parameters(string text)=>Placeholder.Matches(text).Select(m=>m.Groups[1].Value).ToHashSet();
    internal static void Scan(string root, LocalizationDatabase db, bool missingIsError = true)
    {
        foreach(var file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Where(f=>f.EndsWith(".cs",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase)))
        {
            OperationProgress.Check("Reading " + file);
            if(Files.Contains(Path.GetFullPath(file))||FileSelection.IsExcluded(root,file)) continue;
            bool cs=file.EndsWith(".cs",StringComparison.OrdinalIgnoreCase);
            var references = cs ? CSharpLocalization.References(file) : ConfigDocument.Parse(File.ReadAllText(file)).Values.Select(v => (Text: v.Text, Line: v.Line));
            foreach(var (text,n) in references)
            {
                foreach(Match m in Reference.Matches(text))
                {
                    var key=m.Groups["key"].Value;
                    if(db.TryGet(key,out var entry))
                    {
                        entry.References.Add(new(file,n,cs?LocalizationOrigin.CSharp:LocalizationOrigin.Config));
                        if (entry.Text.StartsWith(LocalizationDatabase.RecoveryMarker, StringComparison.Ordinal))
                        {
                            string message = $"Unreviewed recovery placeholder #{key}: {file}:{n}";
                            if (missingIsError) Error(message); else EngineIO.Error.WriteLine("WARNING: " + message);
                        }
                    }
                    else if(key.StartsWith(KSPLocalizer.prefix+"_",StringComparison.Ordinal))
                    {
                        var reference = new SourceReference(file,n,cs?LocalizationOrigin.CSharp:LocalizationOrigin.Config);
                        db.ReserveMissing(key, reference);
                        if (missingIsError) Error($"Missing #{key}: {file}:{n}");
                    }
                }
            }
        }
        foreach(var item in db.Where(x=>x.Value.References.Count==0)) EngineIO.Out.WriteLine($"WARNING: Possibly unused #{item.Key}");
    }
}
