using System.Collections;
using System.Text.RegularExpressions;

namespace KspLocalizer;

[Flags]
internal enum LocalizationOrigin { CSharp = 1, Config = 2, Both = 3 }
internal sealed record LocalizationSettings(string Prefix, int MaxKeyLength, bool NumericTags, int NumericStartAt);
internal sealed record SourceReference(string FilePath, int LineNumber, LocalizationOrigin Origin);
internal sealed class LocalizationEntry(string text, LocalizationOrigin origin)
{
    internal string Text { get; } = text;
    internal LocalizationOrigin Origin { get; set; } = origin;
    internal string Context { get; set; } = "";
    internal HashSet<string> Comments { get; } = new(StringComparer.Ordinal);
    internal HashSet<string> Groups { get; } = new(StringComparer.Ordinal);
    internal HashSet<SourceReference> References { get; } = new();
}
internal sealed class LocalizationDatabase(LocalizationSettings settings) : IEnumerable<KeyValuePair<string, LocalizationEntry>>
{
    private readonly Dictionary<string, LocalizationEntry> entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> reverse = new(StringComparer.Ordinal);
    private int next = settings.NumericStartAt;
    private SourceReference? source;
    internal Dictionary<string, HashSet<SourceReference>> Missing { get; } = new(StringComparer.Ordinal);
    internal const string RecoveryMarker = "[TODO: recover original English] ";
    internal void ReserveMissing(string key, SourceReference reference)
    {
        if (!Missing.TryGetValue(key, out var references)) Missing.Add(key, references = new());
        references.Add(reference);
    }
    internal void RecoverMissing(string key, HashSet<SourceReference> references)
    {
        string tail = key[(settings.Prefix.Length + 1)..];
        string guess = Regex.Replace(tail.Replace('_', ' '), "(?<=[a-z0-9])(?=[A-Z])", " ");
        var entry = new LocalizationEntry(RecoveryMarker + guess, references.Aggregate((LocalizationOrigin)0, (origin, r) => origin | r.Origin));
        entry.References.UnionWith(references);
        entry.Comments.Add("Recovery placeholder; replace with original English and verify formatting arguments.");
        entries.Add(key, entry);
    }
    internal int Count => entries.Count;
    internal bool TryGet(string key, out LocalizationEntry entry) => entries.TryGetValue(key, out entry!);
    internal HashSet<string> ExistingKeys { get; } = new(StringComparer.Ordinal);
    internal void Load(string key, string text, string path)
    {
        if (!ExistingKeys.Add(key)) { ExistingLocalization.Error($"Duplicate English key #{key}: {path}"); return; }
        var origin = Path.GetFileName(path) == "en-us-cfg.cfg" ? LocalizationOrigin.Config : LocalizationOrigin.CSharp;
        entries.Add(key, new LocalizationEntry(text, origin));
        if (!text.StartsWith(RecoveryMarker, StringComparison.Ordinal)) reverse.TryAdd(text, key);
        if (key.StartsWith(settings.Prefix + "_", StringComparison.Ordinal) && int.TryParse(key[(settings.Prefix.Length+1)..], out int number)) next = Math.Max(next, number);
    }
    internal void SetSource(string path, int line, LocalizationOrigin origin) => source = new(path, line, origin);
    internal string GetOrCreateKey(string text, string context = "")
    {
        var reference = source ?? throw new InvalidOperationException("Source reference required");
        string? key = context.Length == 0
            ? (reverse.TryGetValue(text, out var existing) ? existing : null)
            : entries.FirstOrDefault(x => x.Value.Text == text && x.Value.Context == context).Key;
        if (key == null)
        {
            key = LocalizationKeyGenerator.Create(settings, text, k => entries.ContainsKey(k) || Missing.ContainsKey(k), ref next);
            entries.Add(key, new LocalizationEntry(text, reference.Origin) { Context = context });
            if (context.Length == 0) reverse.Add(text, key);
        }
        var entry = entries[key];
        entry.Origin |= reference.Origin;
        entry.References.Add(reference);
        return key;
    }
    internal string GetExplicitKey(string key, string text)
    {
        if (key.StartsWith('#')) key = key[1..];
        if (!Regex.IsMatch(key, @"^[A-Za-z0-9_.-]+$") || !key.StartsWith(settings.Prefix + "_", StringComparison.Ordinal))
            throw new InvalidDataException($"Invalid explicit localization key: {key}");
        var reference = source ?? throw new InvalidOperationException("Source reference required");
        if (!entries.TryGetValue(key, out var entry))
        {
            entries.Add(key, entry = new LocalizationEntry(text, reference.Origin));
            if (!text.StartsWith(RecoveryMarker, StringComparison.Ordinal)) reverse.TryAdd(text, key);
        }
        else if (entry.Text != text) throw new InvalidDataException($"Explicit localization key collision: {key}");
        entry.Origin |= reference.Origin;
        entry.References.Add(reference);
        return key;
    }
    internal void ApplyMetadata(string key, string context, string comment, string group)
    {
        var entry = entries[key];
        if (context.Length != 0)
        {
            if (entry.Context.Length != 0 && entry.Context != context)
                throw new InvalidDataException($"Conflicting contexts for #{key}");
            entry.Context = context;
            if (reverse.TryGetValue(entry.Text, out var mapped) && mapped == key)
            {
                reverse.Remove(entry.Text);
                var other = entries.FirstOrDefault(x => x.Value.Text == entry.Text && x.Value.Context.Length == 0);
                if (other.Key != null) reverse[entry.Text] = other.Key;
            }
        }
        if (comment.Length != 0) entry.Comments.Add(comment);
        if (group.Length != 0) entry.Groups.Add(group);
    }
    public IEnumerator<KeyValuePair<string, LocalizationEntry>> GetEnumerator() => entries.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
internal static class LocalizationKeyGenerator
{
    internal static string Create(LocalizationSettings settings, string text, Func<string,bool> exists, ref int next)
    {
        string key;
        if (settings.NumericTags)
        {
            do { key = $"{settings.Prefix}_{checked(++next)}"; } while (exists(key));
            return key;
        }
        string tail = Regex.Replace(text, "[^A-Za-z0-9]+", "_").Trim('_');
        if (tail.Length == 0) tail = "TXT";
        tail = tail[..Math.Min(tail.Length, settings.MaxKeyLength)];
        string basis = $"{settings.Prefix}_{tail}";
        key = basis;
        int suffix = 0;
        while (exists(key)) key = $"{basis}_DUP{++suffix}";
        return key;
    }
}
