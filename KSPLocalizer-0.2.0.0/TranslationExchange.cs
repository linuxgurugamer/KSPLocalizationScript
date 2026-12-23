using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using System.Text.RegularExpressions;
namespace KspLocalizer;

internal static class TranslationExchange
{
    private static readonly XNamespace Ns = "urn:oasis:names:tc:xliff:document:1.2";
    internal static string Xliff(IEnumerable<TranslationTools.Row> rows, string language) =>
        new XDocument(new XElement(Ns+"xliff", new XAttribute("version","1.2"),
            new XElement(Ns+"file", new XAttribute("original","localization"), new XAttribute("datatype","plaintext"),
                new XAttribute("source-language","en-us"), new XAttribute("target-language",language),
                new XElement(Ns+"body", rows.Select(r=>new XElement(Ns+"trans-unit", new XAttribute("id",r.Key),
                    new XElement(Ns+"source",r.English), new XElement(Ns+"target", new XAttribute("state", r.Status is "Outdated" or "Suggested" ? "needs-review-translation" : r.Translation.Length == 0 ? "new" : "translated"),r.Translation), new XElement(Ns+"note",r.Context))))))).ToString()+"\n";
    internal static List<TranslationTools.Row> ReadXliff(string text, string? language = null)
    {
        var doc=XDocument.Parse(text,LoadOptions.PreserveWhitespace);
        if(doc.Root?.Name != Ns+"xliff" || (string?)doc.Root.Attribute("version")!="1.2") throw new InvalidDataException("Expected XLIFF 1.2");
        foreach (var file in doc.Root!.Elements(Ns+"file"))
        {
            if (!string.Equals((string?)file.Attribute("source-language"), "en-us", StringComparison.OrdinalIgnoreCase) ||
                (language != null && !string.Equals((string?)file.Attribute("target-language"), language, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("XLIFF language mismatch");
        }
        string Plain(XElement? e) => e != null && !e.HasElements ? e.Value : throw new InvalidDataException("Missing or unsupported XLIFF text");
        return doc.Descendants(Ns+"trans-unit").Select(u=>new TranslationTools.Row((string?)u.Attribute("id") ?? throw new InvalidDataException("Missing XLIFF id"),Plain(u.Element(Ns+"source")),Plain(u.Element(Ns+"target")),u.Element(Ns+"note")?.Value??"", ((string?)u.Element(Ns+"target")?.Attribute("state"))?.StartsWith("needs-review-", StringComparison.Ordinal) == true ? "Suggested" : "")).ToList();
    }
    private static string Quote(string value) => JsonSerializer.Serialize(value,new JsonSerializerOptions{Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
    internal static string Po(IEnumerable<TranslationTools.Row> rows,string language,bool template)
    {
        var b=new StringBuilder();
        b.Append("msgid \"\"\nmsgstr \"\"\n\"Content-Type: text/plain; charset=UTF-8\\n\"\n");
        if(!template) b.Append(Quote("Language: "+language+"\n")).Append('\n');
        foreach(var r in rows)
        {
            b.Append('\n');
            if (!template && r.Status is ("Outdated" or "Suggested")) b.Append("#, fuzzy\n");
            foreach(var line in r.Context.Replace("\r", "").Split('\n')) if(line.Length>0) b.Append("#. ").AppendLine(line);
            b.Append("msgctxt ").AppendLine(Quote(r.Key)).Append("msgid ").AppendLine(Quote(r.English)).Append("msgstr ").AppendLine(Quote(template?"":r.Translation));
        }
        return b.ToString();
    }
    internal static List<TranslationTools.Row> ReadPo(string text, string? language = null)
    {
        var rows=new List<TranslationTools.Row>(); var fields=new Dictionary<string,string>(); string? current=null; bool fuzzy=false;
        void Finish()
        {
            if(fields.Count>0 && !(fields.Count==2 && fields.GetValueOrDefault("msgid")=="" && fields.ContainsKey("msgstr")))
            {
                if(!fields.TryGetValue("msgctxt",out var key)||!fields.TryGetValue("msgid",out var source)||!fields.TryGetValue("msgstr",out var target)) throw new InvalidDataException("Incomplete PO entry");
                if(!fuzzy) rows.Add(new(key,source,target,"",""));
            }
            else if (fields.Count == 2 && language != null)
            {
                var declared = fields["msgstr"].Split('\n').FirstOrDefault(l => l.StartsWith("Language:", StringComparison.OrdinalIgnoreCase));
                if (declared != null && !string.Equals(declared[9..].Trim(),language,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("PO language mismatch");
            }
            fields.Clear(); current=null; fuzzy=false;
        }
        string Decode(string s) => JsonSerializer.Deserialize<string>(s) ?? throw new InvalidDataException("Invalid PO string");
        foreach(var raw in text.Split('\n'))
        {
            string line=raw.Trim();
            if(line.Length==0) { Finish(); continue; }
            if(line.StartsWith("#~")) continue;
            if(line.StartsWith("#,")) { if(line[2..].Split(',').Any(x=>x.Trim()=="fuzzy")) fuzzy=true; continue; }
            if(line.StartsWith('#')) continue;
            if(line.StartsWith('"') && current!=null) { fields[current]+=Decode(line); continue; }
            var m=Regex.Match(line,"^(msgctxt|msgid|msgstr)\\s+(\".*\")$");
            if(!m.Success) throw new InvalidDataException("Unsupported PO syntax (plural entries are not supported)");
            current=m.Groups[1].Value;
            if(!fields.TryAdd(current,Decode(m.Groups[2].Value))) throw new InvalidDataException("Duplicate PO field; separate entries with blank lines");
        }
        Finish(); return rows;
    }
}
