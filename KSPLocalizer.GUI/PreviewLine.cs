using System.Text.RegularExpressions;
using KspLocalizer;
namespace KSPLocalizer.GUI;
public sealed record PreviewLine(string Text, int? Number, bool After)
{
    private static string[] Lines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    public static IEnumerable<PreviewLine> Full(string text, bool after) => Lines(text).Select((s,i) => new PreviewLine(s,i+1,after));
    public static IEnumerable<PreviewLine> Diff(string text)
    {
        int old = 0, next = 0; bool hunk = false;
        foreach (string s in Lines(text))
        {
            var match = Regex.Match(s, @"^@@ -(\d+)(?:,\d+)? \+(\d+)(?:,\d+)? @@");
            if (match.Success) { old = int.Parse(match.Groups[1].Value); next = int.Parse(match.Groups[2].Value); hunk = true; }
            else if (hunk && s.StartsWith('-')) { yield return new(s,old++,false); continue; }
            else if (hunk && s.StartsWith('+')) { yield return new(s,next++,true); continue; }
            else if (hunk && s.StartsWith(' ')) { old++; yield return new(s,next++,true); continue; }
            yield return new(s,null,false);
        }
    }
    public static int Resolve(PreviewFile file, PreviewLine row, string current)
    {
        if (row.Number is not int n) return 0;
        var a = Lines(file.Before); var b = Lines(file.After);
        var actual = Lines(current);
        bool before = actual.SequenceEqual(a), after = actual.SequenceEqual(b);
        if (!before && !after) return 0;
        if ((row.After && after) || (!row.After && before)) return Math.Clamp(n,1,actual.Length);
        var source = row.After ? b : a;
        int prefix = 0, suffix = 0;
        while (prefix < Math.Min(source.Length,actual.Length) && source[prefix] == actual[prefix]) prefix++;
        while (suffix < Math.Min(source.Length,actual.Length)-prefix && source[^(suffix+1)] == actual[^(suffix+1)]) suffix++;
        if (n > source.Length-suffix) n += actual.Length-source.Length;
        else if (n > prefix) n = Math.Min(n,Math.Max(prefix+1,actual.Length-suffix));
        return Math.Clamp(n,1,actual.Length);
    }
}
