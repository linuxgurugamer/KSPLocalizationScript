namespace KspLocalizer;

public sealed record RuleProfileEntry(string Section, string Pattern);

public static class RuleProfile
{
    public static IReadOnlyList<string> Sections { get; } = Array.AsReadOnly(new[] {
        "csharp.includemethods", "csharp.excludemethods", "csharp.attributes",
        "csharp.excludeattributes", "cfg.includefields", "cfg.excludefields" });
    public static IReadOnlyList<RuleProfileEntry> Parse(string text) => LocalizationRules.ParseProfile(text);
    public static string Format(IEnumerable<RuleProfileEntry> entries)
    {
        var rows = entries.ToArray();
        foreach (var row in rows)
            if (!Sections.Contains(row.Section) || string.IsNullOrWhiteSpace(row.Pattern) || row.Pattern.IndexOfAny(new[] {'\r','\n'}) >= 0 || row.Pattern.TrimStart().StartsWith('#') || row.Pattern.TrimStart().StartsWith(';') || (row.Pattern.TrimStart().StartsWith('[') && row.Pattern.TrimEnd().EndsWith(']')))
                throw new InvalidDataException("Invalid rule entry.");
        string text = string.Join("\n", rows.GroupBy(r => r.Section).Select(g => "[" + g.Key + "]\n" + string.Join("\n", g.Select(r => r.Pattern)) + "\n"));
        _ = Parse(text);
        return text;
    }
}
