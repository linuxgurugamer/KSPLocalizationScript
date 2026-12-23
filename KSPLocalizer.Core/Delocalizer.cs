using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace KspLocalizer;

internal static class Delocalizer
{
    private static readonly Regex Key = new(@"^#[A-Za-z0-9_.-]+$");
    private static readonly Regex Slot = new(@"<<([1-9][0-9]*)>>");
    private static string Quote(string text) => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(text, true);
    internal static void Run(string root, string output, string language, bool dryRun, bool strict, bool filterPrefix)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Select(Path.GetFullPath).ToArray();
        var dictionaries = new HashSet<string>(comparer);
        var entries = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var path in files.Concat(Directory.Exists(output) ? Directory.EnumerateFiles(output,"*",SearchOption.AllDirectories).Select(Path.GetFullPath) : Array.Empty<string>()).Distinct(comparer))
        {
            if (!path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase) || path.Split(Path.DirectorySeparatorChar).Any(p => p is ".git" or ".ksplocalizer" or "bin" or "obj" or ".vs")) continue;
            var doc = ConfigDocument.Parse(File.ReadAllText(path));
            if (!doc.HasLocalization) continue;
            dictionaries.Add(path);
            if (doc.Errors.Count != 0) throw new InvalidDataException($"Malformed localization dictionary: {path}");
            foreach (var value in doc.Languages.Where(n=>n.Name.Equals(language,StringComparison.OrdinalIgnoreCase)).SelectMany(n=>n.Values).Where(v=>Key.IsMatch(v.Field)))
            {
                if (!entries.TryAdd(value.Field,value.Text.Replace("\\n","\n"))) throw new InvalidDataException($"Duplicate localization key {value.Field}: {path}");
            }
        }
        if (entries.Count == 0) throw new InvalidDataException($"No localization entries found for {language}.");
        int changed = 0, skipped = 0;
        foreach (var path in files.OrderBy(p=>p,StringComparer.Ordinal))
        {
                OperationProgress.Check("Processing " + path);
            if (dictionaries.Contains(path) || FileSelection.IsExcluded(root,path)) continue;
            bool cs = path.EndsWith(".cs",StringComparison.OrdinalIgnoreCase);
            if (cs ? KSPLocalizer.cfgonly : KSPLocalizer.csonly || !path.EndsWith(".cfg",StringComparison.OrdinalIgnoreCase)) continue;
            string source = File.ReadAllText(path);
            var changes = new List<TextChange>();
            bool Eligible(string key) => Key.IsMatch(key) && (!filterPrefix || key.StartsWith("#"+KSPLocalizer.prefix+"_",StringComparison.Ordinal));
            void Skip(int line,string key,string reason) { skipped++; EngineIO.Error.WriteLine($"WARNING: {path}:{line}: {reason} {key}"); ModificationPreview.Note(path,line,reason,key); }
            bool Lookup(string key,int line,out string text)
            {
                if (!entries.TryGetValue(key,out text!) || string.IsNullOrWhiteSpace(text) || text.StartsWith(LocalizationDatabase.RecoveryMarker,StringComparison.Ordinal)) { Skip(line,key,"Missing or unreviewed translation"); return false; }
                return true;
            }
            void Add(TextSpan span,string replacement,int line,string key) { changes.Add(new TextChange(span,replacement)); ModificationPreview.Note(path,line,"delocalized",key); }
            if (cs)
            {
                var tree = CSharpLocalization.Parse(source,path);
                if (tree.GetDiagnostics().Any(d=>d.Severity==DiagnosticSeverity.Error)) { Skip(1,"","Invalid C# syntax"); continue; }
                int Line(SyntaxNode n)=>tree.GetLineSpan(n.Span).StartLinePosition.Line+1;
                foreach(var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (call.Expression.ToString() is not ("Localizer.Format" or "KSP.Localization.Localizer.Format" or "global::KSP.Localization.Localizer.Format")) continue;
                    var args=call.ArgumentList.Arguments;
                    if (args.Count==0 || args[0].Expression is not LiteralExpressionSyntax literal || !literal.IsKind(SyntaxKind.StringLiteralExpression)) { Skip(Line(call),"","Dynamic localization key"); continue; }
                    string key=literal.Token.ValueText;
                    if (!Eligible(key) || !Lookup(key,Line(call),out var text)) continue;
                    if (changes.Any(c=>c.Span.OverlapsWith(call.Span))) { Skip(Line(call),key,"Nested localization call"); continue; }
                    if (call.DescendantTrivia().Any(t=>t.IsDirective || t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia)) || args.Any(a=>a.NameColon!=null || a.RefKindKeyword.RawKind!=0)) { Skip(Line(call),key,"Unsupported call syntax"); continue; }
                    string? replacement=ConvertCall(text,args);
                    if (replacement==null) { Skip(Line(call),key,"Unsupported formatting"); continue; }
                    Add(call.Span,replacement,Line(call),key);
                }
                foreach(var arg in tree.GetRoot().DescendantNodes().OfType<AttributeArgumentSyntax>())
                {
                    if (arg.Expression is not LiteralExpressionSyntax lit || !lit.IsKind(SyntaxKind.StringLiteralExpression) || arg.Parent?.Parent is not AttributeSyntax attr) continue;
                    string name=attr.Name.ToString().Split('.').Last().Replace("global::","");
                    if(name.EndsWith("Attribute",StringComparison.Ordinal)) name=name[..^9];
                    string field=arg.NameEquals?.Name.Identifier.ValueText ?? arg.NameColon?.Name.Identifier.ValueText ?? "";
                    bool supported=name switch { "KSPField"=>field is "guiName" or "guiUnits" or "groupDisplayName", "KSPEvent"=>field is "guiName" or "groupDisplayName", "KSPAction"=>field=="" && attr.ArgumentList!.Arguments[0]==arg, "UI_Toggle"=>field is "enabledText" or "disabledText", _=>false };
                    string key=lit.Token.ValueText;
                    if(!supported || !Eligible(key) || !Lookup(key,Line(arg),out var text)) continue;
                    if(text.Contains("<<") || text.Contains(">>")) { Skip(Line(arg),key,"Unsupported attribute formatting"); continue; }
                    Add(lit.Span,Quote(text),Line(arg),key);
                }
            }
            else
            {
                var doc=ConfigDocument.Parse(source);
                if(doc.Errors.Count!=0) { Skip(1,"","Invalid CFG syntax"); continue; }
                foreach(var value in doc.Values)
                {
                    if(!Eligible(value.Text) || value.Node.Deleted || value.Field.StartsWith('!') || value.Field.StartsWith('-') || !Lookup(value.Text,value.Line,out var text)) continue;
                    if(text.Contains("<<") || text.Contains(">>") || text.Contains("//") || text.IndexOfAny(new[]{'{','}','\0','\r'})>=0 || text!=text.Trim() || text.StartsWith('#') || text.StartsWith('$')) { Skip(value.Line,value.Text,"Unsafe CFG replacement"); continue; }
                    Add(new TextSpan(value.Start,value.Length),text.Replace("\n","\\n"),value.Line,value.Text);
                }
            }
            if(changes.Count==0) continue;
            string result=SourceText.From(source).WithChanges(changes.OrderBy(c=>c.Span.Start)).ToString();
            if(cs ? CSharpLocalization.Parse(result,path).GetDiagnostics().Any(d=>d.Severity==DiagnosticSeverity.Error) : ConfigDocument.Parse(result).Errors.Count!=0) throw new InvalidDataException($"Invalid rewritten file: {path}");
            BackupManager.SaveText(path,source,result); changed+=changes.Count;
        }
        if(strict && skipped!=0) throw new InvalidDataException($"Delocalization skipped {skipped} items; no changes committed.");
        BackupManager.Finish(root,dryRun);
        EngineIO.Out.WriteLine($"Delocalized {changed} references; skipped {skipped}. Dictionaries preserved.");
    }
    private static string? ConvertCall(string text, SeparatedSyntaxList<ArgumentSyntax> args)
    {
        var matches=Slot.Matches(text);
        string remainder=Slot.Replace(text,"");
        if(remainder.Contains("<<") || remainder.Contains(">>")) return null;
        if(args.Count==1) return matches.Count==0 ? Quote(text) : null;
        // Only simple positional slots, each argument consumed once in original order.
        if(matches.Count!=args.Count-1) return null;
        for(int i=0;i<matches.Count;i++) if(matches[i].Groups[1].Value!=(i+1).ToString(System.Globalization.CultureInfo.InvariantCulture)) return null;
        if(args.Skip(1).Any(a=>a.Expression is ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax || a.Expression.IsKind(SyntaxKind.NullLiteralExpression))) return null;
        string format=Slot.Replace(text.Replace("{","{{").Replace("}","}}"),m=>"{"+(int.Parse(m.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture)-1)+"}");
        return "global::System.String.Format("+Quote(format)+", "+string.Join(", ",args.Skip(1).Select(a=>"(object)("+a.Expression.ToFullString().Trim()+")"))+")";
    }
}
