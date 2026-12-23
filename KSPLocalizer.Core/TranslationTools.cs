using System.Text;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;
namespace KspLocalizer;

internal static class TranslationTools
{
    internal sealed record Row(string Key, string English, string Translation, string Context, string Status);
    internal static void Run(string command, string root, string output, LocalizationDatabase db, string language, string format, string? file, bool dryRun, bool strict, bool reuse = false)
    {
        if (ExistingLocalization.Errors != 0) { EngineIO.ExitCode = 1; return; }
        if (!System.Text.RegularExpressions.Regex.IsMatch(language, @"^[a-z]{2,3}(?:-[a-z]{2,4})?$")) throw new ArgumentException("Invalid language identifier");
        var translations = new Dictionary<string, ConfigValue>(StringComparer.Ordinal);
        var documents = new Dictionary<string,string>(ExistingLocalization.Files.Comparer);
        var owners = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var path in ExistingLocalization.Files)
        {
            string text = File.ReadAllText(path); documents[path] = text;
            foreach (var node in ConfigDocument.Parse(text).Languages.Where(n => n.Name == language))
            foreach (var value in node.Values.Where(v => v.Field.StartsWith('#')))
            { translations.Add(value.Field[1..], value); owners.Add(value.Field[1..], path); }
        }
        var history = new TranslationHistory(output);
        if (reuse && command is not ("export" or "report")) throw new ArgumentException("--reuse-translations requires export");
        var rows = db.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x => {
            string english = x.Value.Text.Replace("\n", "\\n");
            string translation = translations.TryGetValue(x.Key,out var v) ? v.Text : "";
            string status = history.Status(language,x.Key,english,x.Value.Context,translation);
            if (reuse && status == "Missing" && history.Suggest(language,english,x.Value.Context) is string suggestion) { translation = suggestion; status = "Suggested"; }
            return new Row("#"+x.Key, english, translation, string.Join("; ", new[] { LocalizationMetadata.Describe(x.Value), string.Join("; ",x.Value.References.OrderBy(r=>r.FilePath).ThenBy(r=>r.LineNumber).Select(r=>$"{Path.GetRelativePath(root,r.FilePath)}:{r.LineNumber}")) }.Where(v=>v.Length != 0)), status);
        }).ToList();
        if (command == "report")
        {
            TranslationSnapshot.Rows = rows.Select(r => new TranslationRow(r.Key,r.English,r.Translation,r.Context,r.Status)).ToArray();
            TranslationSnapshot.History = history.GetRevisions(language);
            int count=rows.Count(r=>r.Status is "Translated" or "Unverified");
            int missing=rows.Count(r=>r.Status=="Missing");
            int outdated=rows.Count(r=>r.Status=="Outdated");
            int unverified=rows.Count(r=>r.Status=="Unverified");
            var obsolete = translations.Keys.Where(k=>!db.TryGet(k,out _)).OrderBy(k=>k,StringComparer.Ordinal).ToList();
            EngineIO.Out.WriteLine($"{language}: {count}/{rows.Count} translated; {missing} missing; {outdated} outdated; {unverified} unverified; {obsolete.Count} obsolete");
            foreach(var row in rows.Where(r=>r.Status is "Missing" or "Outdated" or "Unverified")) EngineIO.Out.WriteLine($"{row.Status}: {row.Key}");
            foreach(var key in obsolete) EngineIO.Out.WriteLine($"Obsolete: #{key}");
            if(strict && count!=rows.Count) EngineIO.ExitCode=1;
            return;
        }
        if (language == "en-us") throw new ArgumentException("Choose a target language other than en-us");
        if (string.IsNullOrWhiteSpace(file)) throw new ArgumentException("--file=PATH is required");
        file=Path.GetFullPath(file);
        if (command == "export")
        {
            if (File.Exists(file)) throw new IOException("Export destination already exists");
            string data = format switch {
                "json" => JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}),
                "xliff" or "xlf" => TranslationExchange.Xliff(rows,language),
                "po" or "pot" => TranslationExchange.Po(rows,language,format=="pot"),
                "csv" or "tsv" => Delimited(rows,format=="tsv"?'\t':','),
                _ => throw new ArgumentException("Supported formats: csv, tsv, json, xliff, xlf, po, pot")
            };
            BackupManager.WriteNew(file,data); BackupManager.Finish(root,dryRun); return;
        }
        var incoming = Read(file,format,language);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var edits = new Dictionary<string,List<(int Start,int Length,string Text)>>(ExistingLocalization.Files.Comparer);
        var additions = new List<string>();
        foreach(var row in incoming)
        {
                OperationProgress.Check("Processing " + row.Key);
            if (row == null || row.Key == null || row.English == null || row.Translation == null) throw new InvalidDataException("Missing translation fields");
            string key=row.Key.TrimStart('#');
            if (!seen.Add(key) || !db.TryGet(key,out var entry)) throw new InvalidDataException($"Duplicate or unknown key: {row.Key}");
            if (row.English != entry.Text.Replace("\n","\\n")) throw new InvalidDataException($"English source changed: {row.Key}; re-export before importing");
            if (string.IsNullOrWhiteSpace(row.Translation) || row.Status is "Outdated" or "Suggested") continue;
            string text=row.Translation;
            if(text!=text.Trim() || text.IndexOfAny(new[]{'\r','\n','{','}','\0'})>=0 || text.Contains("//")) throw new InvalidDataException($"Unsafe CFG translation: {row.Key}");
            if(!ExistingLocalization.Placeholder.Matches(entry.Text).Select(m=>m.Groups[1].Value).ToHashSet().SetEquals(ExistingLocalization.Placeholder.Matches(text).Select(m=>m.Groups[1].Value))) throw new InvalidDataException($"Placeholder mismatch: {row.Key}");
            history.Record(language,key,row.English,entry.Context,text);
            if(translations.TryGetValue(key,out var old))
            {
                if (old.Text == text) continue;
                string path=owners[key]; if(!edits.TryGetValue(path,out var list)) edits[path]=list=new();
                list.Add((old.Start,old.Length,text));
            }
            else additions.Add($"        #{key} = {text}");
        }
        if(additions.Count>0)
        {
            string path=Path.GetFullPath(Path.Combine(output,language+".cfg"));
            if(File.Exists(path))
            {
                string original=File.ReadAllText(path); var doc=ConfigDocument.Parse(original); var nodes=doc.Languages.Where(n=>n.Name==language).ToList();
                if(doc.Errors.Count>0 || nodes.Count!=1) throw new InvalidDataException($"Unsupported destination layout: {path}");
                if(!edits.TryGetValue(path,out var list)) edits[path]=list=new();
                string nl=original.Contains("\r\n")?"\r\n":"\n";
                list.Add((nodes[0].Close,0,nl+string.Join(nl,additions)+nl+"    ")); documents[path]=original;
            }
            else BackupManager.WriteNew(path,"Localization\n{\n    "+language+"\n    {\n"+string.Join("\n",additions)+"\n    }\n}\n");
        }
        foreach(var pair in edits)
        {
            string original=documents[pair.Key], changed=original;
            foreach(var edit in pair.Value.OrderByDescending(e=>e.Start)) changed=changed.Remove(edit.Start,edit.Length).Insert(edit.Start,edit.Text);
            if(ConfigDocument.Parse(changed).Errors.Count>0) throw new InvalidDataException($"Invalid generated CFG: {pair.Key}");
            BackupManager.SaveText(pair.Key,original,changed);
        }
        history.Save();
        BackupManager.Finish(root,dryRun);
    }
    internal static string Delimited(IEnumerable<Row> rows,char delimiter)
    {
        string Q(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
        return string.Join("\n",new[]{string.Join(delimiter,"Key","English","Translation","Context","Status")}.Concat(rows.Select(r=>string.Join(delimiter,Q(r.Key),Q(r.English),Q(r.Translation),Q(r.Context),Q(r.Status)))))+"\n";
    }
    internal static List<Row> Read(string file,string format,string? language = null)
    {
        if(format is "xliff" or "xlf") return TranslationExchange.ReadXliff(File.ReadAllText(file),language);
        if(format=="po") return TranslationExchange.ReadPo(File.ReadAllText(file),language);
        if(format=="json") return JsonSerializer.Deserialize<List<Row>>(File.ReadAllText(file)) ?? throw new InvalidDataException("Invalid JSON");
        if(format is not ("csv" or "tsv")) throw new ArgumentException("Supported import formats: csv, tsv, json, xliff, xlf, po");
        using var parser=new TextFieldParser(file); parser.SetDelimiters(format=="tsv"?"\t":","); parser.HasFieldsEnclosedInQuotes=true; parser.TrimWhiteSpace=false;
        var header=parser.ReadFields(); if(header==null || !header.SequenceEqual(new[]{"Key","English","Translation","Context","Status"})) throw new InvalidDataException("Unexpected translation header");
        var rows=new List<Row>(); while(!parser.EndOfData) { var f=parser.ReadFields(); if(f==null || f.Length!=5) throw new InvalidDataException("Invalid translation row"); rows.Add(new(f[0],f[1],f[2],f[3],f[4])); } return rows;
    }
}
