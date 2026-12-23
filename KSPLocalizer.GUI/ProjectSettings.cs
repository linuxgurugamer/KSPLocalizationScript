using System.Text.Json;

namespace KSPLocalizer.GUI;

public sealed record ProjectProfile(string Name, string Root, string Prefix, string OutputDirectory, string Language, string RulesFile, string IniFile);

public sealed class ProjectSettings
{
    public string PreviewEditor { get; set; } = "";
    public string PreviewEditorArguments { get; set; } = "--goto\n{file}:{line}";
    public string Theme { get; set; } = "System";
    public string ActiveProfile { get; set; } = "";
    public List<ProjectProfile> Profiles { get; set; } = new();
    public List<string> RecentProjects { get; set; } = new();
    public double Width { get; set; } = 1000;
    public double Height { get; set; } = 700;
    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KSPLocalizer", "gui-settings.json");

    public static ProjectSettings Load(string path)
    {
        if (!File.Exists(path)) return new();
        var result = JsonSerializer.Deserialize<ProjectSettings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Empty settings.");
        if (result.Profiles is null || result.RecentProjects is null || result.Profiles.Any(p => p is null || string.IsNullOrWhiteSpace(p.Name) || p.Root is null || p.Prefix is null || p.OutputDirectory is null || p.Language is null || p.RulesFile is null || p.IniFile is null))
            throw new InvalidDataException("Invalid project settings.");
        return result;
    }

    public void Save(string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public void Remember(string root)
    {
        root = Path.GetFullPath(root);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        RecentProjects.RemoveAll(p => string.Equals(p, root, comparison));
        RecentProjects.Insert(0, root);
        if (RecentProjects.Count > 10) RecentProjects.RemoveRange(10, RecentProjects.Count - 10);
    }
}
