using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using KspLocalizer;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private bool OperationRunning;
    private string LastOutput = "No operations executed.";
    private void BuildOperation(StackPanel panel, int index)
    {
        bool reverse = index == 3;
        string command = index == 2 ? "update" : reverse ? "delocalize" : "localize";
        void Field(string label, Control control)
        {
            if (control.Parent is Panel old) old.Children.Remove(control);
            panel.Children.Add(new TextBlock { Text = label }); panel.Children.Add(control);
        }
        CheckBox Check(string label, bool initial = false)
        {
            var c = new CheckBox { Content = label, IsChecked = initial }; panel.Children.Add(c); return c;
        }
        Field("Localization prefix", Prefix);
        var filter = reverse ? Check("Restrict to this prefix") : new CheckBox();
        Field("Localization output / dictionary directory (relative to project or absolute)", OutputDirectory);
        if (reverse) Field("Dictionary language", Language);
        else { Field("Rules file (optional)", RulesFile); Field("INI file (optional)", IniFile); }
        var scope = new ComboBox { ItemsSource = new[] { "C# and CFG", "C# only", "CFG only" }, SelectedIndex = 0 };
        Field("Source files", scope);
        var exclusions = new TextBox { AcceptsReturn = true, MinHeight = 60 }; Field("Excluded directories (one per line)", exclusions);
        var defines = new TextBox(); Field("C# preprocessor definitions (comma separated)", defines);
        var recover = reverse ? new CheckBox() : Check("Recover missing keys with review placeholders");
        var strict = reverse ? Check("Strict: reject missing or unsupported translations") : new CheckBox();
        var numeric = new CheckBox(); var start = new TextBox { Text = "1" }; var max = new TextBox { Text = "25" }; var separate = new CheckBox();
        if (!reverse)
        {
            numeric = Check("Use numeric keys"); Field("Numeric starting value", start); Field("Maximum key length", max);
            separate = Check("Separate part localization CFG");
        }
        if (!reverse) panel.Children.Add(new TextBlock { Text = "Analysis mode: " + AnalysisSettings.Mode + " (configure on Analysis page)", TextWrapping = TextWrapping.Wrap });
        var diff = Check("Include unified diff in output", true);
        var verbose = Check("Verbose diagnostics");
        var confirm = Check("I understand Apply modifies project files and creates managed backups");
        OperationRequest Request(string cmd, bool preview) => new(cmd, RootPath.Text ?? "", Prefix.Text ?? "", OutputDirectory.Text ?? "", Language.Text ?? "", RulesFile.Text ?? "", IniFile.Text ?? "", scope.SelectedItem as string ?? "", exclusions.Text ?? "", preview, diff.IsChecked == true, verbose.IsChecked == true, recover.IsChecked == true, strict.IsChecked == true, filter.IsChecked == true, numeric.IsChecked == true, start.Text ?? "", max.Text ?? "", separate.IsChecked == true, defines.Text ?? "") { Analysis = AnalysisSettings };
        async Task Run(string cmd, bool preview)
        {
            if (!preview && confirm.IsChecked != true) { Status.Text = "Confirm file modifications before applying."; return; }
            confirm.IsChecked = false;
            await RunOperation(Request(cmd, preview));
        }
        if (index == 1) panel.Children.Add(Button("Scan (dry run)", async () => await Run("scan", true)));
        panel.Children.Add(Button("Preview " + command, async () => await Run(command, true)));
        panel.Children.Add(Button("Apply " + command, async () => await Run(command, false)));
        panel.Children.Add(new TextBlock { Text = "Preview does not commit source changes. Apply recalculates the operation using current files and options. Results appear below and on Output.", TextWrapping = TextWrapping.Wrap });
        var log = new TextBox { Text = LastOutput, IsReadOnly = true, AcceptsReturn = true, MinHeight = 150, MaxHeight = 350, TextWrapping = TextWrapping.NoWrap };
        panel.Children.Add(log);
        CurrentLog = log;
    }
    private TextBox? CurrentLog;
    private void BuildOutput(StackPanel panel)
    {
        var log = new TextBox { Text = LastOutput, IsReadOnly = true, AcceptsReturn = true, MinHeight = 300, MaxHeight = 600, TextWrapping = TextWrapping.NoWrap };
        panel.Children.Add(log); CurrentLog = log;
        BuildPreview(panel);
    }
    private async Task RunOperation(OperationRequest request)
    {
        if (OperationRunning) return;
        string[] args;
        try { args = request.Arguments(); }
        catch (Exception ex) { Status.Text = ex.Message; return; }
        OperationRunning = true;
        LastFiles = Array.Empty<PreviewFile>();
        PreviewLabel = "No successful preview available.";
        
        SetOperationControls(false);
        Status.Text = "Running " + request.Command + "…";
        try
        {
            var result = await ExecuteLive(args, CurrentLog);
            if (result.Result.ExitCode == 0) { LastFiles = result.Result.Files; PreviewLabel = (request.Preview || request.Command == "scan" ? "Dry-run plan" : "Completed operation plan") + " — " + request.Command + " — " + args[1]; }
            LastOutput = "Arguments (one per line):\n" + string.Join("\n", args) + "\n\nOutput:\n" + result.Log + "\nExit code: " + result.Result.ExitCode;
            Status.Text = result.Result.Cancelled ? "Operation cancelled" : result.Result.ExitCode == 0 ? "Operation completed" : "Operation failed (exit " + result.Result.ExitCode + ")";
        }
        catch (Exception ex) { LastOutput = ex.ToString(); Status.Text = "Operation failed"; }
        finally
        {
            OperationRunning = false;
            SetOperationControls(true);
            if (CurrentLog != null) CurrentLog.Text = LastOutput;
        }
    }
}
