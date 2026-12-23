using System.Text.RegularExpressions;
namespace KspLocalizer;

internal static class LocalizationRules
{
    private sealed record Rule(string Domain, bool Include, Regex Pattern);
    private static readonly List<Rule> Rules = new();
    internal static void Reset() => Rules.Clear();
    internal static bool IsSection(string section) => section is "csharp.includemethods" or "csharp.excludemethods" or "csharp.attributes" or "csharp.excludeattributes" or "cfg.includefields" or "cfg.excludefields";
    internal static void Add(string section, string line)
    {
        Rules.Add(CreateRule(section, line));
    }
    private static Rule CreateRule(string section, string line)
    {
        string domain = section.StartsWith("cfg.") ? "cfg" : section.EndsWith("attributes") ? "attribute" : "method";
        bool include = !section.Contains("exclude");
        string pattern = line.Trim();
        if (pattern.Length == 0) throw new InvalidDataException("Empty localization rule");
        // Method rules without an argument selector match every direct string argument.
        if (domain == "method" && !pattern.StartsWith("regex=") && !pattern.Contains(':')) pattern += ":*";
        string expression = pattern.StartsWith("regex=") ? pattern[6..] : Regex.Escape(pattern.StartsWith("glob=") ? pattern[5..] : pattern).Replace("\\*", ".*").Replace("\\?", ".");
        var options = RegexOptions.CultureInvariant | RegexOptions.Compiled;
        if (domain == "cfg") options |= RegexOptions.IgnoreCase;
        return new(domain, include, new Regex("\\A(?:" + expression + ")\\z", options, TimeSpan.FromMilliseconds(250)));
    }
    internal static bool Decide(string domain, string target, bool fallback, bool force = false)
    {
        if (Rules.Any(r => r.Domain == domain && !r.Include && r.Pattern.IsMatch(target))) return false;
        return force || Rules.Any(r => r.Domain == domain && r.Include && r.Pattern.IsMatch(target)) || fallback;
    }
    internal static bool DecideMany(string domain, IEnumerable<string> targets, bool fallback, bool force = false)
    {
        var names = targets.ToArray();
        if (Rules.Any(r => r.Domain == domain && !r.Include && names.Any(r.Pattern.IsMatch))) return false;
        return force || fallback || Rules.Any(r => r.Domain == domain && r.Include && names.Any(r.Pattern.IsMatch));
    }
    internal static void LoadProfile(string path)
    {
        Rules.AddRange(ParseProfile(File.ReadAllText(path)).Select(r => CreateRule(r.Section, r.Pattern)));
    }
    internal static IReadOnlyList<RuleProfileEntry> ParseProfile(string text)
    {
        var entries = new List<RuleProfileEntry>();
        string section = "";
        int number = 0;
        foreach (string raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            number++;
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
            try
            {
                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    section = line[1..^1].Trim().ToLowerInvariant();
                    if (!IsSection(section)) throw new InvalidDataException($"Unknown rule section {section}");
                    continue;
                }
                if (!IsSection(section)) throw new InvalidDataException("Missing rule section");
                _ = CreateRule(section, line);
                entries.Add(new(section, line));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
            { throw new InvalidDataException($"Line {number}: {ex.Message}", ex); }
        }
        return entries;
    }
    internal static string ConfigPath(ConfigValue value)
    {
        var parts = new Stack<string>();
        for (ConfigNode? n = value.Node; n != null && n.Parent != null; n = n.Parent) parts.Push(n.Kind);
        return string.Join(".", parts.Append(value.Kind));
    }
}
