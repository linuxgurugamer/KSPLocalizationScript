using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;

namespace KspLocalizer;

internal static class CommandLineInterface
{
    private static readonly string[] Commands = { "scan", "localize", "update", "validate", "report", "export", "import", "revert", "clean", "delocalize" };
    private static readonly string[] Flags = { "recover-missing", "reuse-translations", "diff", "verbose", "quiet", "summary", "strict", "discover-references", "validate-semantic", "semantic", "dry-run", "validate", "update", "revert", "separatepartscfg", "cleanbak", "csonly", "cfgonly" };
    private static readonly string[] Values = { "diff-file", "report-file", "diagnostics", "language", "format", "file", "project", "solution", "configuration", "framework", "reference", "defines", "rules", "prefix", "excludedir", "inifile", "maxLength", "outdir", "numerictags" };
    internal static int Invoke(string[] args, Action<string[]> run)
    {
        var root = new RootCommand("Localize Kerbal Space Program C# and CFG files. Legacy syntax: KSPLocalizer <root> [options].");
        foreach (var name in Commands)
        {
            var command = new Command(name, name switch {
                "delocalize" => "Replace localization references with dictionary text", "scan" => "Preview localization without changing source files", "localize" => "Localize source files", "update" => "Update existing localization", "validate" => "Validate localization dictionaries", "report" => "Report translation coverage", "export" => "Export translations", "import" => "Import translations", "revert" => "Restore the latest backup", _ => "Clean managed backups" });
            var path = new Argument<string>("root", "Localization source directory");
            command.AddArgument(path);
            var flags = Flags.ToDictionary(n => n, n => new Option<bool>("--" + n, "Enable " + n));
            var values = Values.Where(n => n is not ("reference" or "excludedir"))
                .ToDictionary(n => n, n => new Option<string>("--" + n, "Set " + n) { Arity = ArgumentArity.ExactlyOne });
            var repeated = Values.Where(n => n is "reference" or "excludedir")
                .ToDictionary(n => n, n => new Option<string[]>("--" + n,
                    parseArgument: result => result.Tokens.Select(t => t.Value).ToArray(),
                    description: "Set " + n) { Arity = ArgumentArity.OneOrMore, AllowMultipleArgumentsPerToken = false });
            foreach (var option in flags.Values) command.AddOption(option);
            foreach (var option in values.Values) command.AddOption(option);
            foreach (var option in repeated.Values) command.AddOption(option);
            command.SetHandler((InvocationContext context) => {
                var parsed = context.ParseResult;
                var canonical = new List<string> { name, parsed.GetValueForArgument(path) };
                foreach (var pair in flags) if (parsed.GetValueForOption(pair.Value)) canonical.Add("--" + pair.Key);
                foreach (var pair in values)
                {
                    var item = parsed.GetValueForOption(pair.Value);
                    if (item != null) canonical.Add("--" + pair.Key + "=" + item);
                }
                foreach (var pair in repeated)
                {
                    foreach (var item in parsed.GetValueForOption(pair.Value) ?? Array.Empty<string>())
                        canonical.Add("--" + pair.Key + "=" + item);
                }
                try { Environment.ExitCode = 0; run(canonical.ToArray()); context.ExitCode = Environment.ExitCode; }
                catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); context.ExitCode = 2; }
                catch (Exception ex) { Console.Error.WriteLine(ex.Message); context.ExitCode = 1; }
            });
            root.AddCommand(command);
        }
        if (args.Length == 1 && args[0] == "--version") { Console.WriteLine(global::KSPLocalizer.VersionInfo.FullVersion); return 0; }
        if (args.Length == 0) args = new[] { "--help" };
        else if (!Commands.Contains(args[0]) && !args[0].StartsWith("-")) args = new[] { "localize" }.Concat(args).ToArray();
        // Preserve the historical optional numeric starting value and case-insensitive aliases.
        args = args.Select((a, index) => {
            if (a == "-?") return "--help";
            if (a.Equals("--numerictags", StringComparison.OrdinalIgnoreCase)) return index + 1 < args.Length && int.TryParse(args[index + 1], out _) ? "--numerictags" : "--numerictags=1";
            if (!a.StartsWith("--")) return a;
            int equals = a.IndexOf('='); string key = equals < 0 ? a[2..] : a[2..equals];
            var known = Flags.Concat(Values).FirstOrDefault(n => n.Equals(key, StringComparison.OrdinalIgnoreCase));
            return known == null ? a : "--" + known + (equals < 0 ? "" : a[equals..]);
        }).ToArray();
        var result = root.Parse(args);
        if (result.Errors.Count > 0 && !args.Contains("--help") && !args.Contains("-h")) { foreach (var error in result.Errors) Console.Error.WriteLine(error.Message); return 2; }
        return root.Invoke(args);
    }
}
