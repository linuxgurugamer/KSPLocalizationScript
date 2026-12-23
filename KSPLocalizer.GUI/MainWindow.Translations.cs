using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using KspLocalizer;
using System.Text.Json;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private void BuildTranslations(StackPanel panel)
    {
        var language = new TextBox { Text = Language.Text == "en-us" ? "de-de" : Language.Text };
        var directory = new TextBox { Text = OutputDirectory.Text };
        var search = new TextBox { Watermark = "Search keys, English, translations or context" };
        var filter = new ComboBox { ItemsSource = new[] { "All", "Missing", "Translated", "Unverified", "Outdated", "Suggested", "Edited" }, SelectedIndex = 0 };
        var reuse = new CheckBox { Content = "Suggest translations from memory", IsChecked = true };
        var confirm = new CheckBox { Content = "Confirm changes to dictionaries and translation history" };
        var format = new ComboBox { ItemsSource = new[] { "json", "csv", "tsv", "xliff", "po", "pot" }, SelectedIndex = 0 };
        var list = new ListBox { Height = 220 };
        var english = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var edit = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var context = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var history = new TextBox { IsReadOnly = true, AcceptsReturn = true, MaxHeight = 160 };
        var log = new TextBox { IsReadOnly = true, AcceptsReturn = true, MaxHeight = 220 };
        var count = new TextBlock();
        TranslationRow[] rows = []; TranslationRevision[] revisions = []; TranslationRow[] visible = [];
        var pending = new Dictionary<string, TranslationRow>(StringComparer.Ordinal);
        string[]? loaded = null;
        string[] Target()
        {
            if (!ValidateRoot()) throw new ArgumentException("Select a project root.");
            string root = RootPath.Text!; string lang = language.Text?.Trim() ?? "";
            if (lang == "en-us" || !System.Text.RegularExpressions.Regex.IsMatch(lang, @"^[a-z]{2,3}(?:-[a-z]{2,4})?$")) throw new ArgumentException("Select a target language other than en-us.");
            var args = new List<string> { root, "--language=" + lang };
            if (!string.IsNullOrWhiteSpace(directory.Text)) args.Add("--outdir=" + Path.GetFullPath(directory.Text, root));
            return args.ToArray();
        }
        void Refresh()
        {
            string q = search.Text ?? ""; string f = filter.SelectedItem as string ?? "All";
            visible = rows.Select(r => pending.TryGetValue(r.Key, out var changed) ? changed : r).Where(r => (f == "All" || (f == "Edited" ? pending.ContainsKey(r.Key) : r.Status == f)) && new[] { r.Key,r.English,r.Translation,r.Context }.Any(t => t.Contains(q,StringComparison.OrdinalIgnoreCase))).ToArray();
            list.ItemsSource = visible.Select(r => r.Status + " | " + r.Key + " | " + r.English).ToArray();
            list.SelectedIndex = visible.Length == 0 ? -1 : 0;
            count.Text = $"{visible.Length}/{rows.Length} entries; {pending.Count} staged edits";
        }
        list.SelectionChanged += (_, _) => {
            var r = list.SelectedIndex >= 0 && list.SelectedIndex < visible.Length ? visible[list.SelectedIndex] : null;
            english.Text = r?.English ?? ""; edit.Text = r?.Translation ?? ""; context.Text = r?.Context ?? "";
            history.Text = r == null ? "" : string.Join("\n", revisions.Where(h => h.Key == r.Key).Reverse().Select(h => $"{h.ImportedAt:g}: {h.Translation} (source: {h.English}; context: {h.Context})"));
        };
        search.TextChanged += (_, _) => Refresh(); filter.SelectionChanged += (_, _) => Refresh();
        async Task<LocalizationResult> Execute(string[] args)
        {
            if (OperationRunning) throw new InvalidOperationException("Operation already running.");
            OperationRunning = true;  SetOperationControls(false);
            LastFiles = []; PreviewLabel = "No successful preview available.";
            try {
                var result = await ExecuteLive(args, log);
                log.Text = LastOutput = result.Log + "\nExit code: " + result.Result.ExitCode;
                if (result.Result.Succeeded) { LastFiles = result.Result.Files; PreviewLabel = args[0] + (args.Contains("--dry-run") ? " dry-run plan" : " completed"); }
                Status.Text = result.Result.Cancelled ? "Operation cancelled" : result.Result.Succeeded ? "Operation completed" : "Operation failed";
                return result.Result;
            } finally { OperationRunning = false; SetOperationControls(true); }
        }
        async Task Load()
        {
            var target = Target(); var args = new[] { "report" }.Concat(target).Concat(reuse.IsChecked == true ? new[] { "--reuse-translations" } : Array.Empty<string>()).ToArray();
            var result = await Execute(args);
            if (result.Succeeded) { loaded = target; rows = result.Translations.ToArray(); revisions = result.TranslationHistory.ToArray(); pending.Clear(); Refresh(); }
        }
        void ActionButton(string label, Func<Task> action) => panel.Children.Add(Button(label, async () => { try { await action(); } catch (Exception ex) { Status.Text = ex.Message; } }));
        void Field(string label, Control c) { panel.Children.Add(new TextBlock { Text = label }); panel.Children.Add(c); }
        Field("Target language", language); Field("Dictionary directory (optional)", directory); panel.Children.Add(reuse);
        ActionButton("Load / reload translations", async () => { if (pending.Count != 0) throw new InvalidOperationException("Save or discard staged edits first."); await Load(); });
        Field("Search", search); Field("Status filter", filter); panel.Children.Add(count); panel.Children.Add(list);
        Field("English source", english); Field("Translation", edit); Field("Context", context); Field("Translation history", history);
        panel.Children.Add(Button("Stage selected translation / accept suggestion", () => {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= visible.Length) return;
            var r = visible[list.SelectedIndex]; if (string.IsNullOrWhiteSpace(edit.Text)) { Status.Text = "Blank translations cannot be imported."; return; }
            pending[r.Key] = r with { Translation = edit.Text!, Status = "Translated" }; Refresh();
        }));
        panel.Children.Add(Button("Discard all staged edits", () => { pending.Clear(); Refresh(); }));
        panel.Children.Add(confirm);
        async Task Save(bool preview)
        {
            if (pending.Count == 0 || loaded == null || !Target().SequenceEqual(loaded)) throw new InvalidOperationException("Load this target and stage translations first.");
            if (!preview && confirm.IsChecked != true) throw new InvalidOperationException("Confirm changes first.");
            confirm.IsChecked = false;
            string temp = Path.Combine(Path.GetTempPath(), "ksploc-" + Guid.NewGuid().ToString("N") + ".json");
            try { using (var stream = new FileStream(temp, FileMode.CreateNew)) JsonSerializer.Serialize(stream,pending.Values.ToArray());
                var result = await Execute(new[] { "import" }.Concat(loaded).Concat(new[] { "--format=json", "--file="+temp }).Concat(preview ? new[] { "--dry-run" } : Array.Empty<string>()).ToArray());
                if (result.Succeeded && !preview) { pending.Clear(); await Load(); }
            } finally { File.Delete(temp); }
        }
        ActionButton("Preview staged edits", () => Save(true)); ActionButton("Apply staged edits", () => Save(false));
        Field("Exchange format", format);
        ActionButton("Export translations…", async () => {
            var target = Target(); string f = (string)format.SelectedItem!;
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = "translations." + (f == "xliff" ? "xlf" : f) });
            if (file?.TryGetLocalPath() is not string path) return;
            await Execute(new[] { "export" }.Concat(target).Concat(new[] { "--format="+f,"--file="+path }).Concat(reuse.IsChecked == true ? new[] { "--reuse-translations" } : Array.Empty<string>()).ToArray());
        });
        async Task Import(bool preview)
        {
            if (pending.Count != 0) throw new InvalidOperationException("Save or discard staged edits first.");
            if (!preview && confirm.IsChecked != true) throw new InvalidOperationException("Confirm changes first.");
            var target = Target(); string f = (string)format.SelectedItem!; if (f == "pot") throw new ArgumentException("POT is export only.");
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not string path) return;
            confirm.IsChecked = false;
            var result = await Execute(new[] { "import" }.Concat(target).Concat(new[] { "--format="+f,"--file="+path }).Concat(preview ? new[] { "--dry-run" } : Array.Empty<string>()).ToArray());
            if (result.Succeeded && !preview) await Load();
        }
        ActionButton("Preview exchange import…", () => Import(true)); ActionButton("Apply exchange import…", () => Import(false));
        panel.Children.Add(new TextBlock { Text = "Stage edits explicitly. Staged edits remain in this session; apply or discard before loading another target. Export uses saved dictionaries, not staged edits. Review previews on Output.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(log);
    }
}
