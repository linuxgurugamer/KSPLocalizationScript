using System.Text;
using System.Text.Json;
namespace KspLocalizer;

internal static class ModificationPreview
{
    internal static bool Capture;
    internal static IReadOnlyList<PreviewFile> Snapshot = Array.Empty<PreviewFile>();
    internal static bool Diff, Verbose, Summary, Quiet, Json;
    internal static string? DiffFile, ReportFile;
    internal sealed record Decision(string Path, int Line, string Reason, string? Key);
    internal sealed record FileChange(string Path, byte[]? Before, byte[] After);
    private static readonly List<Decision> Decisions = new();
    internal static void Note(string path, int line, string reason, string? key = null)
    {
        if (!Verbose && !Json && ReportFile == null && !Summary) return;
        Decisions.Add(new(path,line,reason,key));
        if (Verbose && !Quiet && !Json) EngineIO.Out.WriteLine($"{path}:{line}: {reason} {key}");
    }
    private static string[] Lines(string text) => text.Length == 0 ? Array.Empty<string>() : text.Split('\n').SkipLast(text.EndsWith('\n') ? 1 : 0).ToArray();
    internal static string Unified(string root, FileChange change)
    {
        // Byte-preserving UTF-8 (including BOM and CRLF); other encodings are not patchable here.
        var utf8 = new UTF8Encoding(false,true);
        string before = utf8.GetString(change.Before ?? Array.Empty<byte>()), after = utf8.GetString(change.After);
        if (before.Contains('\0') || after.Contains('\0')) throw new InvalidDataException("Non-UTF-8 text cannot be represented as a patch: " + change.Path);
        string name = Path.GetRelativePath(root,change.Path).Replace('\\','/');
        if (name.StartsWith("../") || Path.IsPathRooted(name) || name.Any(c => char.IsControl(c) || c == '"' || c == '\\')) throw new InvalidDataException("Unsupported patch path: " + name);
        var a = Lines(before); var b = Lines(after);
        var sb = new StringBuilder();
        sb.Append("--- ").Append(change.Before == null ? "/dev/null" : "a/"+name).Append('\n');
        sb.Append("+++ b/").Append(name).Append('\n');
        if (a.Length == 0 && b.Length == 0) return sb.ToString();
        sb.Append($"@@ -{(a.Length==0?0:1)},{a.Length} +{(b.Length==0?0:1)},{b.Length} @@\n");
        void Add(string[] lines, string original, char prefix) {
            for(int i=0;i<lines.Length;i++) { sb.Append(prefix).Append(lines[i]).Append('\n'); if(i==lines.Length-1 && !original.EndsWith('\n')) sb.Append("\\ No newline at end of file\n"); }
        }
        Add(a,before,'-'); Add(b,after,'+'); return sb.ToString();
    }
    internal static void Render(string root, IEnumerable<FileChange> changes, bool dryRun)
    {
        if (!Capture && !Diff && DiffFile == null && ReportFile == null && !Json && !Summary) return;
        var files = changes.OrderBy(c=>c.Path,StringComparer.Ordinal).ToArray();
        if (Capture) Snapshot = Array.AsReadOnly(files.Select(c => PreviewFile.Create(root, c)).ToArray());
        var destinations = new[] {DiffFile,ReportFile}.OfType<string>().Select(Path.GetFullPath).ToArray();
        var comparer = OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal;
        if(destinations.Distinct(comparer).Count()!=destinations.Length || destinations.Any(p=>File.Exists(p)||Directory.Exists(p)||files.Any(c=>comparer.Equals(c.Path,p)))) throw new IOException("Preview output must be a new, distinct file outside the modification plan.");
        string patch = Diff || DiffFile != null ? string.Concat(files.Select(c=>Unified(root,c))) : "";
        var report = new { dryRun, status="planned", files=files.Select(c=>new { path=c.Path, action=c.Before==null?"create":"update", beforeBytes=c.Before?.Length??0, afterBytes=c.After.Length }), decisions=Decisions, summary=new { created=files.Count(c=>c.Before==null), updated=files.Count(c=>c.Before!=null), localized=Decisions.Count(d=>d.Key!=null) } };
        string json=JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true});
        void Write(string path,string content) { using var stream=new FileStream(path,FileMode.CreateNew); using var writer=new StreamWriter(stream,new UTF8Encoding(false)); writer.Write(content); }
        if(DiffFile!=null) Write(DiffFile,patch);
        if(ReportFile!=null) Write(ReportFile,json);
        if(Json) Output.WriteLine(json);
        else if(!Quiet) { if(Diff) EngineIO.Out.Write(patch); if(Summary) EngineIO.Out.WriteLine($"Summary: {files.Length} planned files; {Decisions.Count(d=>d.Key!=null)} localized expressions/fields."); }
    }
    internal static TextWriter Output = TextWriter.Null;
    internal static void Reset() { Capture = false; Snapshot = Array.Empty<PreviewFile>(); Diff = Verbose = Summary = Quiet = Json = false; DiffFile = ReportFile = null; Decisions.Clear(); Output = TextWriter.Null; }
}
