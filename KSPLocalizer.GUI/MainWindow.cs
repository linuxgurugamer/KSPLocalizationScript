using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Platform.Storage;
using KspLocalizer;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow : Window
{
    private ProjectSettings Settings = new();
    private bool SettingsReadable = true;
    private readonly TextBox RootPath = new();
    private readonly TextBox ProfileName = new();
    private readonly TextBox Prefix = new() { Text = "MyMod" };
    private readonly TextBox OutputDirectory = new();
    private readonly TextBox Language = new() { Text = "en-us" };
    private readonly TextBox RulesFile = new();
    private readonly TextBox IniFile = new();
    private readonly ComboBox Profiles = new();
    private readonly ComboBox Recent = new();
    private readonly ContentControl Page = new();
    private readonly TextBlock Status = new() { Text = "Ready" };
    private readonly ListBox Navigation = new() { MinWidth = 165 };
    private static readonly (string Name, string Description, string Phase)[] Pages =
    [
        ("Overview", "Shared localization engine and application overview.", "10.2"),
        ("Localize", "Scan and localize source files.", "10.4"),
        ("Update", "Update existing localization and recover missing keys.", "10.4"),
        ("Delocalize", "Restore source text from localization dictionaries.", "10.4"),
        ("Validate", "Check localization definitions and references.", "10.5"),
        ("Translations", "Edit, import and export translations.", "10.7"),
        ("Rules", "Configure localization rules.", "10.8"),
        ("Analysis", "Configure Roslyn and MSBuild analysis.", "10.5"),
        ("Backups", "Review and restore managed backups.", "10.9"),
        ("Output", "Review diagnostics and modification previews.", "10.6"),
        ("Settings", "Configure project profiles and preferences.", "10.3")
    ];

    private readonly string SettingsPath;

    public MainWindow() : this(ProjectSettings.DefaultPath) { }

    public MainWindow(string settingsPath)
    {
        SettingsPath = settingsPath;
        Title = "KSPLocalizer " + global::KSPLocalizer.VersionInfo.FullVersion;
        Width = 1000; Height = 700; MinWidth = 640; MinHeight = 420;
        string? loadError = null;
        try { Settings = ProjectSettings.Load(SettingsPath); }
        catch (Exception ex) { SettingsReadable = false; loadError = "Settings could not be loaded; original file preserved: " + ex.Message; }
        Width = double.IsFinite(Settings.Width) ? Math.Clamp(Settings.Width, 640, 1600) : 1000;
        Height = double.IsFinite(Settings.Height) ? Math.Clamp(Settings.Height, 420, 1000) : 700;
        var active = Settings.Profiles.FirstOrDefault(p => p.Name == Settings.ActiveProfile);
        if (active != null) ApplyProfile(active);
        else RootPath.Text = Settings.RecentProjects.FirstOrDefault() ?? "";
        var exit = new MenuItem { Header = "_Exit" };
        exit.Click += (_, _) => Close();
        var about = new MenuItem { Header = "_About" };
        about.Click += (_, _) => Navigation.SelectedIndex = 0;
        var menu = new Menu { ItemsSource = new[] {
            new MenuItem { Header = "_File", ItemsSource = new[] { exit } },
            new MenuItem { Header = "_Help", ItemsSource = new[] { about } }
        }};
        var theme = new ComboBox { ItemsSource = new[] { "System", "Light", "Dark" }, SelectedIndex = Settings.Theme == "Light" ? 1 : Settings.Theme == "Dark" ? 2 : 0, Width = 115 };
        void ApplyTheme() => RequestedThemeVariant = theme.SelectedIndex switch
        { 1 => ThemeVariant.Light, 2 => ThemeVariant.Dark, _ => ThemeVariant.Default };
        ApplyTheme();
        theme.SelectionChanged += (_, _) => { ApplyTheme(); Settings.Theme = theme.SelectedItem as string ?? "System"; Persist(); };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Margin = new Thickness(16, 8) };
        header.Children.Add(new TextBlock { Text = "KSPLocalizer", FontSize = 24, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        header.Children.Add(theme);
        var footer = new Border { Padding = new Thickness(12, 8), Child = BuildOperationFooter() };
        Navigation.ItemsSource = Pages.Select(p => p.Name).ToArray();
        Navigation.SelectionChanged += (_, _) => ShowPage();
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("180,*") };
        body.Children.Add(Navigation);
        var scroll = new ScrollViewer { Content = Page, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Grid.SetColumn(scroll, 1); body.Children.Add(scroll);
        var root = new DockPanel();
        DockPanel.SetDock(menu, Dock.Top); root.Children.Add(menu);
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        var projectBar = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(12, 4) };
        projectBar.Children.Add(new TextBlock { Text = "Project root: ", VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(RootPath, 1); projectBar.Children.Add(RootPath);
        var browse = Button("Browse…", async () => await BrowseRoot()); Grid.SetColumn(browse, 2); projectBar.Children.Add(browse);
        var open = Button("Open", OpenRoot); Grid.SetColumn(open, 3); projectBar.Children.Add(open);
        DockPanel.SetDock(projectBar, Dock.Top); root.Children.Add(projectBar);
        root.Children.Add(body); Content = root;
        Closing += (_, e) => { if (OperationRunning) { e.Cancel = true; return; } if (WindowState == WindowState.Normal) { Settings.Width = Width; Settings.Height = Height; } Persist(); };
        Navigation.SelectedIndex = 0;
        ShowPage();
        if (loadError != null) Status.Text = loadError;
    }

    private StackPanel? TranslationPage;
    private StackPanel? RulePage;
    private void ShowPage()
    {
        int index = Navigation.SelectedIndex;
        if (index < 0 || index >= Pages.Length) return;
        if (index == 5 && TranslationPage != null) { Page.Content = TranslationPage; Status.Text = "Ready"; return; }
        if (index == 6 && RulePage != null) { Page.Content = RulePage; return; }
        var page = Pages[index];
        var panel = new StackPanel { Margin = new Thickness(24), Spacing = 14 };
        panel.Children.Add(new TextBlock { Text = page.Name, FontSize = 26, FontWeight = FontWeight.SemiBold });
        panel.Children.Add(new TextBlock { Text = page.Description, TextWrapping = TextWrapping.Wrap });
        if (index == 0)
        {
            panel.Children.Add(new TextBlock { Text = "Desktop localization and translation management" });
            panel.Children.Add(new TextBlock { Text = "Core commands available: " + string.Join(", ", LocalizationEngine.Commands), TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = "Use Localize to scan or localize, Update for incremental changes, and Delocalize to restore source text.", TextWrapping = TextWrapping.Wrap });
        }
        else if (index is 1 or 2 or 3)
            BuildOperation(panel, index);
        else if (index == 4) BuildValidation(panel);
        else if (index == 5) { BuildTranslations(panel); TranslationPage = panel; }
        else if (index == 6) { BuildRules(panel); RulePage = panel; }
        else if (index == 7) BuildAnalysis(panel);
        else if (index == 8) BuildBackups(panel);
        else if (index == 9)
            BuildOutput(panel);
        else if (index == 10)
            BuildSettings(panel);
        else
            panel.Children.Add(new TextBlock { Text = $"Planned for Phase {page.Phase}. No operations are performed from this page yet.", TextWrapping = TextWrapping.Wrap });
        Page.Content = panel;
        Status.Text = index is 1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 ? "Ready" : index == 10 ? "Project settings" : index == 0 ? "Ready — shared core loaded" : $"{page.Name} — planned for Phase {page.Phase}";
    }
    private static Button Button(string text, Action action)
    {
        var button = new Button { Content = text, Margin = new Thickness(4, 0) };
        button.Click += (_, _) => action();
        return button;
    }

    private async Task BrowseRoot()
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Select project root", AllowMultiple = false });
            if (folders.Count > 0 && folders[0].TryGetLocalPath() is string path) { RootPath.Text = path; OpenRoot(); }
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private bool ValidateRoot()
    {
        if (string.IsNullOrWhiteSpace(RootPath.Text) || !Directory.Exists(RootPath.Text)) { Status.Text = "Select an existing project directory."; return false; }
        RootPath.Text = Path.GetFullPath(RootPath.Text);
        return true;
    }

    private void OpenRoot()
    {
        if (!ValidateRoot()) return;
        Settings.ActiveProfile = "";
        Settings.Remember(RootPath.Text!);
        RefreshLists();
        Status.Text = "Project opened: " + RootPath.Text;
        Persist();
    }

    private void ApplyProfile(ProjectProfile profile)
    {
        ProfileName.Text = profile.Name; RootPath.Text = profile.Root; Prefix.Text = profile.Prefix;
        OutputDirectory.Text = profile.OutputDirectory; Language.Text = profile.Language;
        RulesFile.Text = profile.RulesFile; IniFile.Text = profile.IniFile;
    }

    private void RefreshLists()
    {
        Profiles.ItemsSource = Settings.Profiles.Select(p => p.Name).ToArray();
        Profiles.SelectedItem = Settings.ActiveProfile;
        Recent.ItemsSource = Settings.RecentProjects.ToArray();
    }

    private void Persist()
    {
        if (!SettingsReadable) { Status.Text = "Settings not saved: original settings file could not be read. Repair or rename it and restart."; return; }
        try { Settings.Save(SettingsPath); }
        catch (Exception ex) { Status.Text = "Settings not saved: " + ex.Message; }
    }

    private void BuildSettings(StackPanel panel)
    {
        // Recreate the editor container on navigation, detaching reusable controls first.
        void Field(string label, Control control)
        {
            if (control.Parent is Panel old) old.Children.Remove(control);
            panel.Children.Add(new TextBlock { Text = label }); panel.Children.Add(control);
        }
        RefreshLists();
        Field("Recent projects", Recent);
        panel.Children.Add(Button("Open recent project", () => { if (Recent.SelectedItem is string root) { RootPath.Text = root; OpenRoot(); } }));
        Field("Saved profiles", Profiles);
        panel.Children.Add(Button("Load selected profile", () => {
            if (Profiles.SelectedItem is not string name) return;
            var profile = Settings.Profiles.First(p => p.Name == name);
            if (!Directory.Exists(profile.Root)) { Status.Text = "Profile directory is unavailable."; return; }
            ApplyProfile(profile); Settings.ActiveProfile = name; Settings.Remember(profile.Root); RefreshLists(); Status.Text = "Profile loaded: " + name; Persist();
        }));
        Field("Profile name", ProfileName); Field("Localization prefix", Prefix);
        Field("Output directory (optional)", OutputDirectory); Field("Language", Language);
        Field("Rules file (optional)", RulesFile); Field("INI file (optional)", IniFile);
        panel.Children.Add(Button("Save profile (replace matching name)", () => {
            if (!ValidateRoot()) return;
            string name = ProfileName.Text?.Trim() ?? "";
            if (name.Length == 0 || string.IsNullOrWhiteSpace(Prefix.Text) || string.IsNullOrWhiteSpace(Language.Text)) { Status.Text = "Profile name, prefix and language are required."; return; }
            var profile = new ProjectProfile(name, RootPath.Text!, Prefix.Text!.Trim(), OutputDirectory.Text ?? "", Language.Text!.Trim(), RulesFile.Text ?? "", IniFile.Text ?? "");
            Settings.Profiles.RemoveAll(p => p.Name == name); Settings.Profiles.Add(profile); Settings.ActiveProfile = name;
            Settings.Remember(profile.Root); RefreshLists(); Status.Text = "Profile saved: " + name; Persist();
        }));
        panel.Children.Add(Button("Delete selected saved profile", () => {
            if (Profiles.SelectedItem is not string name) return;
            Settings.Profiles.RemoveAll(p => p.Name == name); if (Settings.ActiveProfile == name) Settings.ActiveProfile = "";
            RefreshLists(); Status.Text = "Profile removed: " + name; Persist();
        }));
        panel.Children.Add(Button("Clear recent projects", () => { Settings.RecentProjects.Clear(); RefreshLists(); Status.Text = "Recent projects cleared."; Persist(); }));
        panel.Children.Add(new TextBlock { Text = "Settings file: " + SettingsPath, TextWrapping = TextWrapping.Wrap });
    }
}
