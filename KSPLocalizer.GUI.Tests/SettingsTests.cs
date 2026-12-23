using KSPLocalizer.GUI;
using Xunit;
namespace KSPLocalizer.GUI.Tests;
public sealed class SettingsTests
{
    [Fact]
    public void SettingsRoundTripAndRecentLimit()
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var settings = new ProjectSettings { Theme = "Dark", ActiveProfile = "Test" };
            settings.Profiles.Add(new ProjectProfile("Test", directory, "TestMod", "Localization", "de-de", "", ""));
            for (int i = 0; i < 12; i++) settings.Remember(Path.Combine(directory, i.ToString()));
            settings.Remember(Path.Combine(directory, "5"));
            string path = Path.Combine(directory, "settings.json");
            settings.Save(path);
            var loaded = ProjectSettings.Load(path);
            Assert.Equal("Dark", loaded.Theme);
            Assert.Equal(settings.Profiles.ToArray(), loaded.Profiles.ToArray());
            Assert.Equal(10, loaded.RecentProjects.Count);
            Assert.Equal(Path.Combine(directory, "5"), loaded.RecentProjects[0]);
            Assert.Equal(10, loaded.RecentProjects.Distinct().Count());
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
