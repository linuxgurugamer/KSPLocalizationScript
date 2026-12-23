using System.Text.RegularExpressions;
namespace KspLocalizer;

// Lossless source spans; values are line-oriented as in KSP ConfigNode files.
internal sealed class ConfigNode(string name, ConfigNode? parent, int start)
{
    internal string Name { get; } = name;
    internal ConfigNode? Parent { get; } = parent;
    internal int Start { get; } = start;
    internal int Close { get; set; } = -1;
    internal List<ConfigNode> Children { get; } = new();
    internal List<ConfigValue> Values { get; } = new();
    internal string Kind => Regex.Match(Name.TrimStart('@','%','+','!','-','$','&'), @"^[\w-]+").Value;
    internal bool Deleted => Name.StartsWith('!') || Name.StartsWith('-') || (Parent?.Deleted ?? false);
}
internal sealed record ConfigValue(ConfigNode Node, string Field, string Text, int Start, int Length, int Line)
{
    internal string Kind => Regex.Match(Field.TrimStart('@','%','+','!','-','$','&'), @"^[\w-]+").Value;
}
internal sealed class ConfigDocument
{
    internal ConfigNode Root { get; } = new("", null, 0);
    internal List<ConfigValue> Values { get; } = new();
    internal List<string> Errors { get; } = new();
    internal static ConfigDocument Parse(string source)
    {
        var doc = new ConfigDocument(); var node = doc.Root;
        string? pending = null; int pendingStart = 0; int offset = 0; int line = 0;
        foreach (Match m in Regex.Matches(source, @"[^\r\n]*(?:\r\n|\r|\n|$)"))
        {
            if (m.Length == 0) continue;
            line++; offset = m.Index;
            string raw = m.Value.TrimEnd('\r','\n');
            int end = raw.Length;
            // A URL's scheme delimiter is not a comment.
            for (int j=0; j+1<end; j++) if(raw[j]=='/' && raw[j+1]=='/' && (j==0 || raw[j-1]!=':')) { end=j; break; }
            int i=0;
            while(i<end)
            {
                while(i<end && char.IsWhiteSpace(raw[i])) i++;
                if(i==end) break;
                if(raw[i]=='{')
                {
                    if(pending==null) { doc.Errors.Add($"Line {line}: unnamed node"); break; }
                    var child=new ConfigNode(pending,node,pendingStart); node.Children.Add(child); node=child; pending=null; i++; continue;
                }
                if(raw[i]=='}')
                {
                    if(pending!=null || node==doc.Root) { doc.Errors.Add($"Line {line}: unexpected closing brace"); break; }
                    node.Close=offset+i; node=node.Parent!; i++; continue;
                }
                int start=i; int brackets=0;
                while(i<end)
                {
                    char c=raw[i]; if(c=='[') brackets++; else if(c==']') brackets--;
                    if(brackets==0 && (c=='=' || c=='{' || c=='}')) break; i++;
                }
                string name=raw[start..i].Trim();
                if(i<end && raw[i]=='=')
                {
                    if(pending!=null || name.Length==0) { doc.Errors.Add($"Line {line}: invalid assignment"); break; }
                    int a=++i; while(a<end && char.IsWhiteSpace(raw[a])) a++;
                    int b=end; while(b>a && char.IsWhiteSpace(raw[b-1])) b--;
                    // Inline closing braces are recognized only for nodes opened on this line.
                    int close=b; var n=node;
                    while(close>a && raw[close-1]=='}' && n!=doc.Root && n.Start>=offset) { close--; while(close>a && char.IsWhiteSpace(raw[close-1])) close--; n=n.Parent!; }
                    b=close;
                    var value=new ConfigValue(node,name,raw[a..b],offset+a,b-a,line); node.Values.Add(value); doc.Values.Add(value);
                    i=b; if(n==node) i=end; continue;
                }
                if(pending!=null || name.Length==0) { doc.Errors.Add($"Line {line}: unexpected node header"); break; }
                pending=name; pendingStart=offset+start;
            }
        }
        if(node!=doc.Root || pending!=null) doc.Errors.Add("Unbalanced or incomplete ConfigNode structure");
        return doc;
    }
    internal IEnumerable<ConfigNode> Languages => Root.Children.Where(n=>n.Kind=="Localization").SelectMany(n=>n.Children);
    internal bool HasLocalization => Root.Children.Any(n=>n.Kind=="Localization");
}
