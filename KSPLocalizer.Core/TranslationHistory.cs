using System.Text.Json;
namespace KspLocalizer;

// Only explicitly imported translations are verified against a source revision.
internal sealed class TranslationHistory
{
    public sealed record Revision(string Language, string Key, string English, string Context, string Translation, DateTimeOffset ImportedAt);
    private readonly string path;
    private readonly string? original;
    private readonly List<Revision> revisions;
    internal TranslationHistory(string output)
    {
        path = Path.Combine(output, "translation-history.json");
        original = File.Exists(path) ? File.ReadAllText(path) : null;
        revisions = original == null ? new() : JsonSerializer.Deserialize<List<Revision>>(original) ?? throw new InvalidDataException("Invalid translation history");
        if (revisions.Any(r => r == null || r.Language == null || r.Key == null || r.English == null || r.Context == null || r.Translation == null)) throw new InvalidDataException("Invalid translation history entry");
    }
    internal TranslationRevision[] GetRevisions(string language) => revisions.Where(r => r.Language == language).Select(r => new TranslationRevision("#"+r.Key,r.English,r.Context,r.Translation,r.ImportedAt)).ToArray();
    internal string Status(string language, string key, string english, string context, string translation)
    {
        if (string.IsNullOrWhiteSpace(translation)) return "Missing";
        var last = revisions.LastOrDefault(r => r.Language == language && r.Key == key);
        if (last == null || last.Translation != translation) return "Unverified";
        return last.English == english && last.Context == context ? "Translated" : "Outdated";
    }
    internal void Record(string language, string key, string english, string context, string translation)
    {
        if (Status(language,key,english,context,translation) == "Translated") return;
        revisions.Add(new(language,key,english,context,translation,DateTimeOffset.UtcNow));
    }
    internal string? Suggest(string language, string english, string context)
    {
        var matches = revisions.Where(r => r.Language == language && r.English == english && r.Context == context)
            .Select(r => r.Translation).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }
    internal void Save()
    {
        if (revisions.Count == 0 && original == null) return;
        string data = JsonSerializer.Serialize(revisions,new JsonSerializerOptions { WriteIndented = true }) + "\n";
        if (original == null) BackupManager.WriteNew(path,data);
        else if (original != data) BackupManager.SaveText(path,original,data);
    }
}
