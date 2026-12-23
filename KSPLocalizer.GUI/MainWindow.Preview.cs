using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using KspLocalizer;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private IReadOnlyList<PreviewFile> LastFiles = Array.Empty<PreviewFile>();
    private string PreviewLabel = "No successful preview available.";
    private void BuildPreview(StackPanel panel)
    {
        panel.Children.Add(new TextBlock { Text = PreviewLabel, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = $"{LastFiles.Count} files: {LastFiles.Count(f => f.Created)} new, {LastFiles.Count(f => !f.Created)} updated" });
        var files = new ListBox { ItemsSource = LastFiles.Select(f => (f.Created ? "CREATE  " : "UPDATE  ") + f.Path).ToArray(), MaxHeight = 180 };
        panel.Children.Add(files);
        var mode = new ComboBox { ItemsSource = new[] { "Unified diff", "Side by side (full files)" }, SelectedIndex = 0 };
        panel.Children.Add(mode);
        var view = new ContentControl(); panel.Children.Add(view);
        panel.Children.Add(new TextBlock { Text = "Double-click a numbered line to open the saved file. Configure a line-aware editor below.", TextWrapping = TextWrapping.Wrap });
        var editor = new TextBox { Text = Settings.PreviewEditor, Watermark = "Editor executable (blank = system default)" };
        var arguments = new TextBox { Text = Settings.PreviewEditorArguments, AcceptsReturn = true, Height = 65, Watermark = "One argument per line; {file} and {line}" };
        panel.Children.Add(editor); panel.Children.Add(arguments);
        panel.Children.Add(Button("Save editor settings", () => { Settings.PreviewEditor = editor.Text ?? ""; Settings.PreviewEditorArguments = arguments.Text ?? ""; Persist(); }));
        ListBox TextView(PreviewFile file, IEnumerable<PreviewLine> lines)
        {
            var rows = lines.ToArray();
            var list = new ListBox { ItemsSource = rows.Select(r => r.Number is int n ? $"{n,6}  {r.Text}" : $"        {r.Text}").ToArray(), Height = 350, FontFamily = new FontFamily("monospace") };
            list.DoubleTapped += (_, e) => {
                if (e.Source is not Avalonia.Visual visual) return;
                var item = visual.FindAncestorOfType<ListBoxItem>(includeSelf: true);
                if (item == null) return;
                int index = list.IndexFromContainer(item);
                if (index >= 0 && index < rows.Length && rows[index].Number is int line)
                    OpenPreviewLine(file, rows[index], editor.Text ?? "", arguments.Text ?? "");
            };
            return list;
        }
        void Refresh()
        {
            int i = files.SelectedIndex;
            if (i < 0 || i >= LastFiles.Count) { view.Content = new TextBlock { Text = "Select a changed file." }; return; }
            var file = LastFiles[i];
            if (mode.SelectedIndex == 0) view.Content = TextView(file, PreviewLine.Diff(file.UnifiedDiff ?? file.DiffError ?? "No patch available."));
            else
            {
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                var before = new StackPanel(); before.Children.Add(new TextBlock { Text = file.Created ? "Before (new file)" : "Before" }); before.Children.Add(TextView(file, PreviewLine.Full(file.Before, false)));
                var after = new StackPanel(); after.Children.Add(new TextBlock { Text = "After" }); after.Children.Add(TextView(file, PreviewLine.Full(file.After, true)));
                grid.Children.Add(before); Grid.SetColumn(after, 1); grid.Children.Add(after); view.Content = grid;
            }
        }
        files.SelectionChanged += (_, _) => Refresh(); mode.SelectionChanged += (_, _) => Refresh();
        files.SelectedIndex = LastFiles.Count == 0 ? -1 : 0; Refresh();
        panel.Children.Add(Button("Save unified patch…", async () => {
            if (LastFiles.Count == 0 || LastFiles.Any(f => f.UnifiedDiff == null)) { Status.Text = "No complete patch available."; return; }
            try
            {
                var target = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = "localization.patch" });
                if (target == null) return;
                // Never overwrite an existing file or a planned source destination.
                var path = target.TryGetLocalPath();
                if (path == null || LastFiles.Any(f => string.Equals(f.Path, path, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))) { Status.Text = "Choose a new local patch file outside the plan."; return; }
                using var stream = new FileStream(path, FileMode.CreateNew);
                using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
                await writer.WriteAsync(string.Concat(LastFiles.Select(f => f.UnifiedDiff)));
                Status.Text = "Patch saved.";
            }
            catch (Exception ex) { Status.Text = ex.Message; }
        }));
    }
    private void OpenPreviewLine(PreviewFile file, PreviewLine row, string editor, string arguments)
    {
        try
        {
            if (!File.Exists(file.Path)) { Status.Text = "File does not exist yet; apply changes before opening it."; return; }
            string current = File.ReadAllText(file.Path);
            int line = PreviewLine.Resolve(file, row, current);
            if (line == 0) { Status.Text = "Preview is stale; refresh it before opening a line."; return; }
            var info = new ProcessStartInfo();
            if (string.IsNullOrWhiteSpace(editor)) { info.FileName = file.Path; info.UseShellExecute = true; }
            else
            {
                info.FileName = editor.Trim(); info.UseShellExecute = false;
                // One argument per line; no shell or command-line quoting required.
                foreach (string arg in arguments.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    info.ArgumentList.Add(Regex.Replace(arg.TrimEnd('\r'), @"\{(file|line)\}", m => m.Groups[1].Value == "file" ? file.Path : line.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
            Process.Start(info)?.Dispose();
            Status.Text = string.IsNullOrWhiteSpace(editor) ? "Opened file with system association (line navigation unavailable)." : $"Opened file at line {line} (proposed lines may be approximate).";
        }
        catch (Exception ex) { Status.Text = "Could not open editor: " + ex.Message; }
    }
}
