namespace KSPLocalizer.GUI;

internal sealed record OperationRequest(string Command, string Root, string Prefix, string OutputDirectory,
    string Language, string RulesFile, string IniFile, string Scope, string Exclusions,
    bool Preview, bool Diff, bool Verbose, bool Recover, bool Strict, bool FilterPrefix,
    bool Numeric, string NumericStart, string MaxLength, bool SeparateParts, string Defines)
{
    internal AnalysisOptions Analysis { get; init; } = new();
    internal string[] Arguments()
    {
        if (Command is not ("scan" or "localize" or "update" or "delocalize" or "validate")) throw new ArgumentException("Unsupported operation.");
        if (!Directory.Exists(Root)) throw new ArgumentException("Select an existing project directory.");
        string root = Path.GetFullPath(Root);
        bool reverse = Command == "delocalize";
        var args = new List<string> { Command, root };
        void Value(string name, string value) { if (!string.IsNullOrWhiteSpace(value)) args.Add("--" + name + "=" + value.Trim()); }
        void Flag(string name, bool enabled) { if (enabled) args.Add("--" + name); }
        void FileOption(string name, string value, bool mustExist)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            string path = Path.GetFullPath(value.Trim(), root);
            if (mustExist && !File.Exists(path)) throw new ArgumentException("File not found: " + path);
            Value(name, path);
        }
        if (Command == "validate")
        {
            FileOption("outdir", OutputDirectory, false);
            return args.ToArray();
        }
        if (!reverse || FilterPrefix)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(Prefix, @"^[A-Za-z0-9_.-]+$")) throw new ArgumentException("Invalid localization prefix.");
            Value("prefix", Prefix);
        }
        FileOption("outdir", OutputDirectory, false);
        if (!reverse) { FileOption("rules", RulesFile, true); FileOption("inifile", IniFile, true); }
        if (Scope == "C# only") Flag("csonly", true);
        else if (Scope == "CFG only") Flag("cfgonly", true);
        else if (Scope != "C# and CFG") throw new ArgumentException("Invalid source scope.");
        foreach (string dir in Exclusions.Split(new[] {'\r','\n'}, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) Value("excludedir", dir);
        if (!reverse && Scope != "CFG only") args.AddRange(Analysis.Arguments(root, Defines));
        else Value("defines", Defines);
        Flag("dry-run", Preview || Command == "scan"); Flag("diff", Diff); Flag("summary", true); Flag("verbose", Verbose);
        if (reverse)
        {
            if (string.IsNullOrWhiteSpace(Language)) throw new ArgumentException("Language is required.");
            Value("language", Language); Flag("strict", Strict);
        }
        else
        {
            Flag("recover-missing", Recover); Flag("separatepartscfg", SeparateParts);
            if (!int.TryParse(MaxLength, out int max) || max < 1) throw new ArgumentException("Maximum key length must be positive.");
            Value("maxLength", max.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (Numeric)
            {
                if (!int.TryParse(NumericStart, out int start) || start < 1) throw new ArgumentException("Numeric start must be positive.");
                Value("numerictags", start.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        return args.ToArray();
    }
}

internal sealed record AnalysisOptions(string Mode = "Syntax only", bool Validate = false,
    bool Discover = false, string References = "", string Project = "", string Configuration = "Release", string Framework = "")
{
    internal IEnumerable<string> Arguments(string root, string defines)
    {
        var args = new List<string>();
        void Value(string key, string value) { if (!string.IsNullOrWhiteSpace(value)) args.Add("--" + key + "=" + value.Trim()); }
        string ExistingFile(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Select an analysis file.");
            var path = Path.GetFullPath(value.Trim(), root);
            if (!File.Exists(path)) throw new ArgumentException("File not found: " + path);
            return path;
        }
        if (Mode is "Project" or "Solution")
        {
            if (!string.IsNullOrWhiteSpace(defines)) throw new ArgumentException("Project analysis uses evaluated preprocessor definitions; clear manual definitions.");
            Value(Mode == "Project" ? "project" : "solution", ExistingFile(Project));
            Value("configuration", Configuration); Value("framework", Framework);
        }
        else if (Mode is "Syntax only" or "Lightweight semantic")
        {
            Value("defines", defines);
            if (Mode == "Lightweight semantic")
            {
                args.Add("--semantic");
                if (Discover) args.Add("--discover-references");
                foreach (var reference in References.Split(new[] {'\r', '\n'}, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    Value("reference", ExistingFile(reference));
            }
        }
        else throw new ArgumentException("Invalid analysis mode.");
        if (Validate && Mode != "Syntax only") args.Add("--validate-semantic");
        return args;
    }
}
