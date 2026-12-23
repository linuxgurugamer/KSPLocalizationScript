using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private AnalysisOptions AnalysisSettings = new();
    private void BuildValidation(StackPanel panel)
    {
        if (OutputDirectory.Parent is Panel old) old.Children.Remove(OutputDirectory);
        panel.Children.Add(new TextBlock { Text = "Dictionary directory (optional)" });
        panel.Children.Add(OutputDirectory);
        panel.Children.Add(new TextBlock { Text = "Checks existing localization definitions, references and placeholders. Semantic rewrite checks are available on Analysis.", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(Button("Validate localization", async () => await RunOperation(AnalysisRequest("validate", ""))));
        BuildOutput(panel);
    }
    private OperationRequest AnalysisRequest(string command, string defines) => new(command, RootPath.Text ?? "", Prefix.Text ?? "", OutputDirectory.Text ?? "", Language.Text ?? "", RulesFile.Text ?? "", IniFile.Text ?? "", "C# only", "", true, true, true, false, false, false, false, "1", "25", false, defines) { Analysis = AnalysisSettings };
    private void BuildAnalysis(StackPanel panel)
    {
        void Field(string label, Control control) { panel.Children.Add(new TextBlock { Text = label }); panel.Children.Add(control); }
        var modes = new[] { "Syntax only", "Lightweight semantic", "Project", "Solution" };
        var mode = new ComboBox { ItemsSource = modes, SelectedIndex = Array.IndexOf(modes, AnalysisSettings.Mode) };
        var validate = new CheckBox { Content = "Validate proposed semantic changes", IsChecked = AnalysisSettings.Validate };
        var discover = new CheckBox { Content = "Discover assembly references", IsChecked = AnalysisSettings.Discover };
        var references = new TextBox { Text = AnalysisSettings.References, AcceptsReturn = true, MinHeight = 65 };
        var project = new TextBox { Text = AnalysisSettings.Project };
        var configuration = new TextBox { Text = AnalysisSettings.Configuration };
        var framework = new TextBox { Text = AnalysisSettings.Framework };
        var defines = new TextBox();
        Field("Analysis mode", mode); panel.Children.Add(validate); panel.Children.Add(discover);
        Field("Assembly references (one path per line)", references);
        panel.Children.Add(Button("Add assembly references…", async () => {
            try {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Select assemblies", AllowMultiple = true });
                var paths = files.Select(f => f.TryGetLocalPath()).OfType<string>();
                references.Text = string.Join("\n", new[] { references.Text ?? "" }.Concat(paths).Where(x => x.Length != 0));
            } catch (Exception ex) { Status.Text = ex.Message; }
        }));
        Field("MSBuild project or solution path", project);
        panel.Children.Add(Button("Browse project or solution…", async () => {
            try {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Select project or solution", AllowMultiple = false });
                if (files.Count > 0 && files[0].TryGetLocalPath() is string path) project.Text = path;
            } catch (Exception ex) { Status.Text = ex.Message; }
        }));
        Field("Build configuration", configuration); Field("Target framework (optional)", framework); Field("Manual definitions for this scan", defines);
        void Save()
        {
            AnalysisSettings = new(mode.SelectedItem as string ?? "Syntax only", validate.IsChecked == true, discover.IsChecked == true, references.Text ?? "", project.Text ?? "", configuration.Text ?? "", framework.Text ?? "");
        }
        panel.Children.Add(Button("Use analysis settings for localization", () => { Save(); Status.Text = "Analysis settings selected for this session."; }));
        panel.Children.Add(Button("Analyze (dry-run C# scan)", async () => { Save(); await RunOperation(AnalysisRequest("scan", defines.Text ?? "")); }));
        panel.Children.Add(new TextBlock { Text = "Project and solution modes use evaluated references and definitions. Manual references are used only in lightweight semantic mode. Save settings before leaving this page. Analysis scans never commit changes.", TextWrapping = TextWrapping.Wrap });
        BuildOutput(panel);
    }
}
