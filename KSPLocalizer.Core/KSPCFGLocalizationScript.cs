// KSP_Part_Localizer.cs

using System.Globalization;
using System.Text;

namespace KspLocalizer
{
    internal static class KSPCFGPartLocalizer
    {
        // --------------------------------------------------------
        // Main localization workflow
        // --------------------------------------------------------
        internal static int LocalizeParts(string gameDataPath, LocalizationDatabase keyToText, string outdir, bool csonly, Action? beforeWrite = null)
        {
            var cfgFiles = Directory.EnumerateFiles(gameDataPath, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal).ToList();
            int modifiedFiles = 0;
            int initialKeyToTextCount = 0;
            if (!csonly)
            {
                initialKeyToTextCount = keyToText.Count;

                foreach (string file in cfgFiles)
                {
                OperationProgress.Check("Processing " + file);
                    if (!FileSelection.IsExcluded(gameDataPath, file) && !ExistingLocalization.Files.Contains(Path.GetFullPath(file)))
                    {
                        {
                            string original = File.ReadAllText(file);
                            var doc = ConfigDocument.Parse(original);
                            if (doc.Errors.Count != 0) { EngineIO.Out.WriteLine($"WARNING: Skipping {file}: {string.Join("; ", doc.Errors)}"); continue; }
                            if (doc.HasLocalization) continue;
                            var edits = new List<(ConfigValue Value, string Key)>();
                            foreach (var value in doc.Values)
                            {
                                if (!IsDisplayField(value) || value.Text.Length == 0 || value.Text.StartsWith('#') || IsNumeric(value.Text) || value.Text.Contains("$") || value.Text.Contains('{') || value.Text.Contains('}') || PatternSearch.ContainsAny(value.Text, KSPLocalizer.excludeStrings)) continue;
                                keyToText.SetSource(file, value.Line, LocalizationOrigin.Config);
                                var key = keyToText.GetOrCreateKey(value.Text);
                                edits.Add((value,key));
                                ModificationPreview.Note(file,value.Line,"localized",key);
                            }
                            if (edits.Count > 0)
                            {
                                var rewritten = new StringBuilder(original);
                                foreach (var edit in edits.OrderByDescending(e=>e.Value.Start)) rewritten.Remove(edit.Value.Start, edit.Value.Length).Insert(edit.Value.Start, "#" + edit.Key);
                                BackupManager.SaveText(file, original, rewritten.ToString());
                                modifiedFiles++;
                            }
                        }
                    }
                }
            }
            beforeWrite?.Invoke();
            WriteLocalizationFiles(gameDataPath, keyToText, outdir);

            int c = keyToText.Count - initialKeyToTextCount;

            EngineIO.Out.WriteLine($"\nCfg Files Processed:\n");

            EngineIO.Out.WriteLine($" {cfgFiles.Count} *.cfg files; modified {modifiedFiles}; generated {c} unique keys.");
            EngineIO.Out.WriteLine($"\nTotal of {keyToText.Count} keys");
            return 0;
        }

        // --------------------------------------------------------
        // Helpers
        // --------------------------------------------------------
        private static void SaveWithBackup(string file, IEnumerable<string> newLines)
        {
            BackupManager.Save(file, newLines);
            EngineIO.Out.WriteLine($"Planned update {file}");

        }

        /// <summary>
        /// Determines if a cfg field should be localized.
        /// </summary>
        internal static List<string> celestialBodies = new(); // legacy INI compatibility
        private static bool IsDisplayField(ConfigValue value)
        {
            if (value.Node.Deleted || value.Field.StartsWith('!') || value.Field.StartsWith('-') || value.Field.StartsWith('$') || value.Field.StartsWith('+')) return false;
            string field = value.Kind.ToLowerInvariant();
            string node = value.Node.Kind.ToLowerInvariant();
            string parent = value.Node.Parent?.Kind.ToLowerInvariant() ?? "";
            if (field is "name" or "resourcename" or "transformname" or "animationname" or "id") return false;
            for (ConfigNode? n = value.Node; n != null; n = n.Parent)
                if (n.Name.StartsWith('+') || n.Name.StartsWith('$') || n.Kind.Equals("Localization", StringComparison.OrdinalIgnoreCase)) return false;
            return LocalizationRules.Decide("cfg", LocalizationRules.ConfigPath(value), BuiltInField(value, field, node, parent));
        }
        private static bool BuiltInField(ConfigValue value, string field, string node, string parent)
        {
            if (node == "results" && parent == "experiment_definition") return true;
            if (node == "part" && field is ("title" or "description" or "manufacturer" or "tags")) return true;
            if (node == "experiment_definition" && field == "title") return true;
            if (node == "module" && (field is "guiname" or "guiunits" or "groupdisplayname" or "tooltip" || field.EndsWith("actionname") || field.EndsWith("eventname"))) return true;
            if (node == "subtype" && parent == "module" && field is ("title" or "description")) return true;
            if (node == "variant" && field is ("displayname" or "description")) return true;
            if (node == "b9_tank_type" && field == "title") return true;
            return PatternSearch.ContainsAny(value.Field, KSPLocalizer.includeStrings);
        }

        private static bool IsNumeric(string s) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _);

        // Localization file writers
        // --------------------------------------------------------
        private static void WriteLocalizationFiles(string gameDataPath, LocalizationDatabase keyToText, string outdir)
        {
            string locDir = Path.Combine(gameDataPath, KspCSLocalizer.LocalizationFolder);
            if (outdir != "")
                locDir = outdir;


            WriteCfg(Path.Combine(locDir, "en-us.cfg"), keyToText);
            WriteCsv(Path.Combine(locDir, "en-us.csv"), keyToText);
        }

        private static void WriteCfg(string path, LocalizationDatabase keyToText)
        {
            if (KSPLocalizer.separatePartsCfg)
            {
                string p = Path.Combine(Path.GetDirectoryName(path)!, "en-us-cs.cfg");
                WriteCfgFile(p, keyToText, LocalizationOrigin.CSharp);
                p = Path.Combine(Path.GetDirectoryName(path)!, "en-us-cfg.cfg");
                WriteCfgFile(p, keyToText, LocalizationOrigin.Config);
            }
            else
                WriteCfgFile(path, keyToText, LocalizationOrigin.Both);
        }

        private static string RecoveryComments(LocalizationEntry entry, string newline)
        {
            if (!entry.Text.StartsWith(LocalizationDatabase.RecoveryMarker, StringComparison.Ordinal)) return "";
            return "        // TODO: Recover original English text and verify formatting arguments." + newline +
                string.Concat(entry.References.OrderBy(r => r.FilePath, StringComparer.Ordinal).ThenBy(r => r.LineNumber)
                    .Select(r => $"        // Source: {Path.GetFileName(r.FilePath).Replace("\r", " ").Replace("\n", " ")}:{r.LineNumber}" + newline));
        }

        private static void WriteCfgFile(string path, LocalizationDatabase keyToText, LocalizationOrigin origin)
        {
            var additions = keyToText.Where(kvp => !keyToText.ExistingKeys.Contains(kvp.Key) && (origin == LocalizationOrigin.Both || (origin == LocalizationOrigin.Config ? kvp.Value.Origin == LocalizationOrigin.Config : (kvp.Value.Origin & LocalizationOrigin.CSharp) != 0))).ToList();
            if (File.Exists(path))
            {
                if (additions.Count == 0) return;
                string original = File.ReadAllText(path);
                var doc = ConfigDocument.Parse(original);
                var english = doc.Languages.Where(n=>n.Name == "en-us").ToList();
                if (doc.Errors.Count != 0 || english.Count != 1) throw new InvalidDataException($"Unsupported output layout: {path}");
                int position = english[0].Close;
                string newline = original.Contains("\r\n") ? "\r\n" : "\n";
                int lineStart = original.LastIndexOf('\n', Math.Max(0, position-1)) + 1;
                if (original[lineStart..position].All(char.IsWhiteSpace)) position = lineStart;
                string insertion = (position == lineStart ? "" : newline) + string.Concat(additions.Select(kvp=>RecoveryComments(kvp.Value, newline) + $"        #{kvp.Key} = {kvp.Value.Text.Replace("\n", "\\n")}" + newline));
                BackupManager.SaveText(path, original, original.Insert(position, insertion));
                return;
            }
            if (additions.Count == 0) return;
            using var sw = new StringWriter();
            sw.WriteLine(KSPLocalizer.firstCfgLine);
            sw.WriteLine("Localization");
            sw.WriteLine("{");
            sw.WriteLine("    en-us");
            sw.WriteLine("    {");
            foreach (var kvp in additions)
            {
                if (origin == LocalizationOrigin.Both || (origin == LocalizationOrigin.Config ? kvp.Value.Origin == LocalizationOrigin.Config : (kvp.Value.Origin & LocalizationOrigin.CSharp) != 0))
                {
                    string key = "";
                    foreach (var c in kvp.Value.Text)
                    {
                        if (c == '\n')
                        {
                            key += '\\';
                            key += 'n';
                        }
                        else
                            key += c;
                    }

                    sw.Write(RecoveryComments(kvp.Value, sw.NewLine));
                    sw.WriteLine($"        #{kvp.Key} = {key}");
                }
            }
            sw.WriteLine("    }");
            sw.WriteLine("}");
            BackupManager.WriteNew(path, sw.ToString());
        }

        private static void WriteCsv(string path, LocalizationDatabase keyToText)
        {
            using var sw = new StringWriter();
            sw.WriteLine(KSPLocalizer.firstCsvLine);
            foreach (var kvp in keyToText.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                string textEscaped = kvp.Value.Text.Replace("\"", "\"\"");

                string key = "";
                foreach (var c in textEscaped)
                {
                    if (c == '\n')
                    {
                        key += '\\';
                        key += 'n';
                    }
                    else
                        key += c;
                }

                sw.WriteLine($"\"{kvp.Key}\",\"{key}\"");
            }
            if (!File.Exists(path)) BackupManager.WriteNew(path, sw.ToString());
            else if (File.ReadAllText(path) != sw.ToString()) BackupManager.Save(path, sw.ToString().TrimEnd('\r', '\n').Split(Environment.NewLine));
        }
    }
}

