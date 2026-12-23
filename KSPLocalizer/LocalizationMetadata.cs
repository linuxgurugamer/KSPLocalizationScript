using System.Text.Json;
namespace KspLocalizer;

internal static class LocalizationMetadata
{
    internal sealed record Directive(string Context, string Comment, string Group)
    {
        internal bool HasValues => Context.Length + Comment.Length + Group.Length > 0;
    }
    internal sealed record Row(string Key, string Context, string[] Comments, string[] Groups);
    internal static Directive Parse(IEnumerable<string> comments)
    {
        string Get(string name)
        {
            var matches = comments.Where(c => c == name || c.StartsWith(name + " ", StringComparison.Ordinal)).ToArray();
            if (matches.Length == 0) return "";
            if (matches.Length != 1 || matches[0].Length == name.Length || string.IsNullOrWhiteSpace(matches[0][name.Length..]))
                throw new InvalidDataException($"Invalid or duplicate {name} directive");
            return matches[0][name.Length..].Trim();
        }
        return new(Get("LOC_CONTEXT"), Get("LOC_COMMENT"), Get("LOC_GROUP"));
    }
    private static string PathFor(string output) => Path.Combine(output, "localization-metadata.json");
    internal static void Load(string output, LocalizationDatabase db)
    {
        string path = PathFor(output);
        if (!File.Exists(path)) return;
        var rows = JsonSerializer.Deserialize<Row[]>(File.ReadAllText(path)) ?? throw new InvalidDataException("Invalid localization metadata");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row == null || row.Key == null || row.Context == null || row.Comments == null || row.Groups == null || row.Comments.Any(v => v == null) || row.Groups.Any(v => v == null) || !seen.Add(row.Key))
                throw new InvalidDataException("Invalid or duplicate localization metadata row");
            if (!db.TryGet(row.Key, out _)) continue;
            db.ApplyMetadata(row.Key, row.Context, "", "");
            foreach (var comment in row.Comments) db.ApplyMetadata(row.Key, "", comment, "");
            foreach (var group in row.Groups) db.ApplyMetadata(row.Key, "", "", group);
        }
    }
    internal static void Save(string output, LocalizationDatabase db)
    {
        var rows = db.Where(x => x.Value.Context.Length != 0 || x.Value.Comments.Count != 0 || x.Value.Groups.Count != 0)
            .OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new Row(x.Key, x.Value.Context,
                x.Value.Comments.OrderBy(v => v, StringComparer.Ordinal).ToArray(), x.Value.Groups.OrderBy(v => v, StringComparer.Ordinal).ToArray())).ToArray();
        string path = PathFor(output);
        if (rows.Length == 0 && !File.Exists(path)) return;
        string data = JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }) + "\n";
        if (File.Exists(path)) { string old = File.ReadAllText(path); if (old != data) BackupManager.SaveText(path, old, data); }
        else BackupManager.WriteNew(path, data);
    }
    internal static string Describe(LocalizationEntry entry) => string.Join("; ",
        new[] { entry.Context.Length == 0 ? "" : "Context: " + entry.Context }
        .Concat(entry.Groups.OrderBy(v => v, StringComparer.Ordinal).Select(v => "Group: " + v))
        .Concat(entry.Comments.OrderBy(v => v, StringComparer.Ordinal).Select(v => "Comment: " + v)).Where(v => v.Length != 0));
}
