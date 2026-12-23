using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Media;
using KspLocalizer;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private void BuildRules(StackPanel panel)
    {
        var rows = new List<RuleProfileEntry>();
        var list = new ListBox { Height = 180 };
        var section = new ComboBox { ItemsSource = RuleProfile.Sections, SelectedIndex = 0 };
        var pattern = new TextBox { Watermark = "Method:argument, attribute.field, CFG.path, glob= or regex=" };
        var preview = new TextBox { IsReadOnly = true, AcceptsReturn = true, MinHeight = 150, FontFamily = new FontFamily("monospace") };
        var message = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var discard = new CheckBox { Content = "Allow replacing unsaved rule edits" };
        string? savedPath = null;
        bool dirty = false;
        void Refresh(int selected = -1)
        {
            list.ItemsSource = rows.Select(r => r.Section + " | " + r.Pattern).ToArray();
            list.SelectedIndex = selected;
            preview.Text = RuleProfile.Format(rows);
            message.Text = (savedPath ?? "New profile") + (dirty ? " — unsaved changes" : "") + $" | {rows.Count} rules";
        }
        void Guard() { if (dirty && discard.IsChecked != true) throw new InvalidOperationException("Save edits or allow discarding them first."); }
        void Run(Action action) { try { action(); } catch (Exception ex) { message.Text = ex.Message; } }
        void AddButton(string label, Action action) => panel.Children.Add(Button(label, () => Run(action)));
        void Load(string path)
        {
            Guard(); var loaded = RuleProfile.Parse(File.ReadAllText(path));
            rows.Clear(); rows.AddRange(loaded); savedPath = path; dirty = false; discard.IsChecked = false; Refresh();
        }
        panel.Children.Add(new TextBlock { Text = "Exclusions override inclusions. Method selectors can use argument indices, names or signatures. CFG patterns are case-insensitive.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(discard);
        AddButton("New profile", () => { Guard(); rows.Clear(); savedPath = null; dirty = false; discard.IsChecked = false; Refresh(); });
        AddButton("Load active profile", () => { if (!ValidateRoot() || string.IsNullOrWhiteSpace(RulesFile.Text)) throw new InvalidOperationException("Select an active rules file in Settings."); Load(Path.GetFullPath(RulesFile.Text!, RootPath.Text!)); });
        panel.Children.Add(Button("Open profile / bundled example…", async () => { try { Guard(); var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false }); if (files.Count > 0 && files[0].TryGetLocalPath() is string path) Load(path); } catch (Exception ex) { message.Text = ex.Message; } }));
        panel.Children.Add(list); panel.Children.Add(section); panel.Children.Add(pattern);
        list.SelectionChanged += (_, _) => { int i = list.SelectedIndex; if (i >= 0 && i < rows.Count) { section.SelectedItem = rows[i].Section; pattern.Text = rows[i].Pattern; } };
        void Edit(bool replace)
        {
            int i = list.SelectedIndex;
            if (replace && (i < 0 || i >= rows.Count)) throw new InvalidOperationException("Select a rule first.");
            var row = new RuleProfileEntry((string)section.SelectedItem!, pattern.Text?.Trim() ?? "");
            _ = RuleProfile.Format(new[] { row });
            if (replace) rows[i] = row; else { i = rows.Count; rows.Add(row); }
            dirty = true; Refresh(i);
        }
        AddButton("Add rule", () => Edit(false)); AddButton("Update selected rule", () => Edit(true));
        AddButton("Remove selected rule", () => { int i = list.SelectedIndex; if (i < 0 || i >= rows.Count) return; rows.RemoveAt(i); dirty = true; Refresh(); });
        AddButton("Validate profile", () => { _ = RuleProfile.Parse(RuleProfile.Format(rows)); message.Text = "Profile is valid."; });
        panel.Children.Add(new TextBlock { Text = "Configuration preview (normalized; comments are not retained)" }); panel.Children.Add(preview);
        panel.Children.Add(Button("Save as new profile…", async () => { try {
            string text = RuleProfile.Format(rows);
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = "CustomRules.ini" });
            if (file?.TryGetLocalPath() is not string path) return;
            using (var stream = new FileStream(path, FileMode.CreateNew)) using (var writer = new StreamWriter(stream)) writer.Write(text);
            savedPath = path; dirty = false; Refresh();
        } catch (Exception ex) { message.Text = ex.Message; } }));
        AddButton("Use saved profile for localization", () => { if (dirty || savedPath == null || !File.Exists(savedPath)) throw new InvalidOperationException("Save or load a profile first."); _ = RuleProfile.Parse(File.ReadAllText(savedPath)); RulesFile.Text = savedPath; message.Text = "Active rules: " + savedPath + " (save project profile in Settings to persist)."; });
        panel.Children.Add(message); Refresh();
    }
}
