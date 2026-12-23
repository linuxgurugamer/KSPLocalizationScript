using Avalonia.Controls;
using Avalonia.Media;
using KspLocalizer;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private void BuildBackups(StackPanel panel)
    {
        var sessions = new ListBox { MinHeight = 100, MaxHeight = 240 };
        var details = new TextBox { IsReadOnly = true, AcceptsReturn = true, MinHeight = 150, MaxHeight = 350 };
        var confirm = new CheckBox { Content = "I understand restoration changes files and cleanup permanently removes backup history" };
        string? loadedRoot = null;
        IReadOnlyList<BackupSession> history = Array.Empty<BackupSession>();
        async Task Work(Func<string, string> action, bool refresh)
        {
            if (OperationRunning) return;
            string root;
            try { root = Path.GetFullPath(RootPath.Text ?? ""); if (!Directory.Exists(root)) throw new IOException("Select an existing project root."); }
            catch (Exception ex) { Status.Text = ex.Message; return; }
            OperationRunning = true;
            
            SetOperationControls(false);
            try
            {
                string message = await Task.Run(() => action(root));
                if (refresh)
                {
                    history = await Task.Run(() => LocalizationEngine.GetBackupHistory(root));
                    loadedRoot = root; sessions.ItemsSource = history; sessions.SelectedIndex = history.Count > 0 ? 0 : -1;
                    if (history.Count == 0) details.Text = "No managed backup sessions.";
                }
                Status.Text = message;
            }
            catch (Exception ex) { Status.Text = ex.Message; details.Text = ex.Message; loadedRoot = null; sessions.ItemsSource = null; }
            finally { OperationRunning = false; SetOperationControls(true); }
        }
        sessions.SelectionChanged += (_, _) =>
        {
            confirm.IsChecked = false;
            if (sessions.SelectedItem is BackupSession run)
                details.Text = string.Join("\n", run.Files.Select(f => $"{(f.Created ? "CREATE" : "UPDATE")} {f.Path}\nBackup: {(f.BackupValid ? "OK" : "INVALID")} | Current: {(f.CurrentMatches ? "matches run" : "differs from run")}"));
        };
        panel.Children.Add(Button("Refresh history and checksums", async () => await Work(_ => "History refreshed", true)));
        panel.Children.Add(sessions); panel.Children.Add(details);
        panel.Children.Add(new TextBlock { Text = "Only the newest restorable session can be restored. Older sessions may differ from current files. Cleanup removes all managed history, not legacy backups.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(confirm);
        panel.Children.Add(Button("Restore selected session", async () =>
        {
            if (confirm.IsChecked != true || sessions.SelectedItem is not BackupSession run) { Status.Text = "Select a session and confirm restoration."; return; }
            confirm.IsChecked = false;
            await Work(root => { if (root != loadedRoot) throw new InvalidOperationException("Refresh history for this project first."); LocalizationEngine.RestoreBackup(root, run.Id); return "Session restored"; }, true);
        }));
        panel.Children.Add(Button("Clean all managed backups", async () =>
        {
            if (confirm.IsChecked != true) { Status.Text = "Confirm permanent cleanup first."; return; }
            confirm.IsChecked = false;
            await Work(root => { if (root != loadedRoot) throw new InvalidOperationException("Refresh history for this project first."); using var output = new StringWriter(); using var errors = new StringWriter(); var result = LocalizationEngine.Execute(new[] { "clean", root }, output, errors); if (!result.Succeeded) throw new IOException(errors.ToString()); return output.ToString(); }, true);
        }));
    }
}
