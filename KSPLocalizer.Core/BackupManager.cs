using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
namespace KspLocalizer;

internal static class BackupManager
{
    private static readonly StringComparer Comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly Dictionary<string, Change> Plan = new(Comparer);
    internal static void Reset() => Plan.Clear();
    private sealed record Change(string Path, byte[]? Before, byte[] After);
    public sealed record Entry(string Path, string? Backup, string? BeforeHash, string AfterHash);
    public sealed record Manifest(string Id, string Root, string State, List<Entry> Entries);
    private static string Store(string root) => Path.Combine(Path.GetFullPath(root), ".ksplocalizer", "backups");
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[]? Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
    private static string? Digest(byte[]? bytes) => bytes == null ? null : Hash(bytes);
    internal static void Save(string path, IEnumerable<string> lines)
    {
        var original = Read(path) ?? throw new FileNotFoundException(path);
        using var reader = new StreamReader(new MemoryStream(original), Encoding.UTF8, true);
        string old = reader.ReadToEnd();
        var encoding = reader.CurrentEncoding;
        string newline = old.Contains("\r\n") ? "\r\n" : old.Contains('\n') ? "\n" : old.Contains('\r') ? "\r" : Environment.NewLine;
        string text = string.Join(newline, lines) + (old.EndsWith('\n') || old.EndsWith('\r') ? newline : "");
        byte[] preamble = encoding.GetPreamble();
        Stage(path, original, (original.AsSpan().StartsWith(preamble) ? preamble : Array.Empty<byte>()).Concat(encoding.GetBytes(text)).ToArray());
    }
    internal static void SaveText(string path, string expected, string text)
    {
        var original = Read(path) ?? throw new FileNotFoundException(path);
        using var reader = new StreamReader(new MemoryStream(original), Encoding.UTF8, true);
        if (reader.ReadToEnd() != expected) throw new IOException($"File changed during scan: {path}");
        var encoding = reader.CurrentEncoding;
        var preamble = encoding.GetPreamble();
        Stage(path, original, (original.AsSpan().StartsWith(preamble) ? preamble : Array.Empty<byte>()).Concat(encoding.GetBytes(text)).ToArray());
    }
    internal static void WriteNew(string path, string text) => Stage(path, null, new UTF8Encoding(false).GetBytes(text));
    private static void Stage(string path, byte[]? before, byte[] after)
    {
        path = Path.GetFullPath(path);
        if (Plan.ContainsKey(path)) throw new InvalidOperationException($"Duplicate planned write: {path}");
        if (before != null && before.AsSpan().SequenceEqual(after)) return;
        Plan.Add(path, new(path, before, after));
    }
    private static void AtomicWrite(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }
        finally { File.Delete(temp); }
    }
    private static void Put(string path, byte[]? bytes) { if (bytes == null) File.Delete(path); else AtomicWrite(path, bytes); }
    private static void SaveManifest(string dir, Manifest manifest) => AtomicWrite(Path.Combine(dir,"manifest.json"), JsonSerializer.SerializeToUtf8Bytes(manifest, new JsonSerializerOptions { WriteIndented = true }));
    private static Manifest LoadManifest(string dir) => JsonSerializer.Deserialize<Manifest>(File.ReadAllBytes(Path.Combine(dir,"manifest.json"))) ?? throw new InvalidDataException("Invalid manifest");
    private static IEnumerable<string> Runs(string root) => Directory.Exists(Store(root)) ? Directory.GetDirectories(Store(root)).Where(d => !Path.GetFileName(d).StartsWith("staging-", StringComparison.Ordinal)).OrderByDescending(x=>x,StringComparer.Ordinal) : Array.Empty<string>();
    private static FileStream Lock(string root)
    {
        string dir = Store(root); Directory.CreateDirectory(dir);
        return new FileStream(Path.Combine(dir,"run.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }
    internal static void Finish(string root, bool dryRun)
    {
        try { Commit(root, dryRun); }
        finally { Plan.Clear(); }
    }
    private static void Commit(string root, bool dryRun)
    {
        OperationProgress.Check("Preparing modification preview");
        ModificationPreview.Render(root, Plan.Values.Select(c=>new ModificationPreview.FileChange(c.Path,c.Before,c.After)),dryRun);
        EngineIO.Out.WriteLine($"Planned changes: {Plan.Count}");
        foreach (var c in Plan.Values) EngineIO.Out.WriteLine($"  {(c.Before == null ? "CREATE" : "UPDATE")} {c.Path}");
        OperationProgress.CommitBoundary();
        if (dryRun || Plan.Count == 0) return;
        using var guard = Lock(root);
        foreach (var dir in Runs(root)) if (LoadManifest(dir).State is "prepared" or "reverting") throw new InvalidOperationException($"Incomplete run: {dir}; use --revert to recover.");
        foreach (var c in Plan.Values) if (Digest(Read(c.Path)) != Digest(c.Before)) throw new IOException($"File changed during planning: {c.Path}");
        string id = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff") + "_" + Guid.NewGuid().ToString("N")[..8];
        string run = Path.Combine(Store(root),id);
        string staging = Path.Combine(Store(root), "staging-" + id); Directory.CreateDirectory(staging);
        var entries = new List<Entry>();
        int n=0;
        try
        {
        foreach (var c in Plan.Values)
        {
            string? backup = c.Before == null ? null : $"{++n:D6}.bin";
            if (backup != null) AtomicWrite(Path.Combine(staging,backup),c.Before!);
            entries.Add(new(c.Path,backup,Digest(c.Before),Hash(c.After)));
        }
        SaveManifest(staging,new Manifest(id,Path.GetFullPath(root),"prepared",entries));
        Directory.Move(staging,run);
        }
        catch { if (Directory.Exists(staging)) Directory.Delete(staging,true); throw; }
        var manifest = new Manifest(id,Path.GetFullPath(root),"prepared",entries);
        var applied = new List<Change>();
        try
        {
            foreach (var c in Plan.Values)
            {
                if (Digest(Read(c.Path)) != Digest(c.Before)) throw new IOException($"File changed: {c.Path}");
                AtomicWrite(c.Path,c.After); applied.Add(c);
            }
            SaveManifest(run,manifest with { State = "committed" });
        }
        catch
        {
            foreach (var c in applied.AsEnumerable().Reverse())
            {
                if (Digest(Read(c.Path)) != Hash(c.After)) throw new IOException($"Rollback conflict: {c.Path}; recovery manifest: {run}");
                Put(c.Path,c.Before);
            }
            SaveManifest(run,manifest with { State = "rolledback" }); throw;
        }
        EngineIO.Out.WriteLine($"Committed run {id}");
    }
    internal static IReadOnlyList<BackupSession> History(string root)
    {
        var sessions = new List<BackupSession>();
        foreach (var dir in Runs(root))
        {
            var m = LoadManifest(dir);
            if (!Comparer.Equals(m.Root, Path.GetFullPath(root))) throw new InvalidDataException("Manifest root mismatch");
            var files = m.Entries.Select(e => new BackupFile(e.Path, e.Backup == null,
                e.Backup == null ? e.BeforeHash == null : File.Exists(Path.Combine(dir, e.Backup)) && Digest(Read(Path.Combine(dir, e.Backup))) == e.BeforeHash,
                Digest(Read(e.Path)) == e.AfterHash)).ToArray();
            sessions.Add(new BackupSession(m.Id, m.State, Array.AsReadOnly(files)));
        }
        return sessions.AsReadOnly();
    }
    internal static void Restore(string root, string? expectedId = null)
    {
        using var guard = Lock(root);
        foreach (var dir in Runs(root))
        {
            var m = LoadManifest(dir);
            if (m.State is not ("committed" or "prepared" or "reverting")) continue;
            if (!Comparer.Equals(m.Root,Path.GetFullPath(root))) throw new InvalidDataException("Manifest root mismatch");
            if (expectedId != null && m.Id != expectedId) throw new InvalidOperationException("Backup history changed; refresh before restoring.");
            var restore = new List<(Entry Entry, byte[]? Before, byte[]? Current)>();
            foreach (var e in m.Entries)
            {
                var before = e.Backup == null ? null : File.ReadAllBytes(Path.Combine(dir,e.Backup));
                if (Digest(before) != e.BeforeHash) throw new IOException($"Backup checksum mismatch: {e.Path}");
                var current = Read(e.Path); var hash = Digest(current);
                if (m.State != "committed" && hash == e.BeforeHash) continue;
                if (hash != e.AfterHash) throw new IOException($"Revert refused: file changed since run: {e.Path}");
                restore.Add((e,before,current));
            }
            OperationProgress.CommitBoundary();
            SaveManifest(dir,m with { State = "reverting" });
            foreach (var item in restore.AsEnumerable().Reverse())
            {
                if (Digest(Read(item.Entry.Path)) != Digest(item.Current)) throw new IOException($"Revert conflict: {item.Entry.Path}");
                Put(item.Entry.Path,item.Before);
            }
            SaveManifest(dir,m with { State = "reverted" });
            EngineIO.Out.WriteLine($"Reverted run {m.Id}"); return;
        }
        if (expectedId != null) throw new InvalidOperationException("Selected run is no longer restorable.");
        EngineIO.Out.WriteLine("No managed runs to revert. Legacy backups are untouched.");
    }
    internal static void Clean(string root)
    {
        using var guard = Lock(root);
        var dirs = Runs(root).ToArray();
        if (dirs.Any(d=>LoadManifest(d).State is "prepared" or "reverting")) throw new InvalidOperationException("Recover incomplete runs before cleaning.");
        OperationProgress.CommitBoundary();
        foreach (var dir in dirs) Directory.Delete(dir,true);
        foreach (var dir in Directory.GetDirectories(Store(root), "staging-*")) Directory.Delete(dir,true);
        EngineIO.Out.WriteLine("Managed run history removed; legacy backups untouched.");
    }
}
internal static class FileSelection
{
    internal static bool IsExcluded(string root, string file)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
        string directory = relative.Contains('/') ? relative[..relative.LastIndexOf('/')] : "";
        string padded = "/" + directory + "/";
        foreach (string exclusion in KSPLocalizer.excludeDirs.Concat(new[] { "bin", "obj", ".git", ".vs", ".ksplocalizer", "Localization" }))
        {
            string normalized = exclusion.Replace('\\', '/').Trim('/');
            if (normalized.Length > 0 && padded.Contains("/" + normalized + "/", comparison)) return true;
        }
        return PatternSearch.ContainsAny(Path.GetFileName(file), KSPLocalizer.excludeFiles);
    }
}
