using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using KSPLocalizer.GUI;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(KSPLocalizer.GUI.Tests.TestAppBuilder))]
namespace KSPLocalizer.GUI.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public sealed class WindowTests
{
    [AvaloniaFact]
    public void EveryNavigationPageBuilds()
    {
        WithWindow(window =>
        {
            var navigation = Assert.Single(window.GetLogicalDescendants().OfType<ListBox>(), x => x.MinWidth == 165);
            string[] pages = ["Overview", "Localize", "Update", "Delocalize", "Validate", "Translations", "Rules", "Analysis", "Backups", "Output", "Settings"];
            Assert.Equal(pages, navigation.ItemsSource!.Cast<string>().ToArray());
            for (int i = 0; i < pages.Length; i++)
            {
                navigation.SelectedIndex = i;
                Assert.Contains(window.GetLogicalDescendants().OfType<TextBlock>(), x => x.Text == pages[i] && x.FontSize == 26);
            }
        });
    }

    [AvaloniaFact]
    public void IdleWindowHasDisabledCancelButton()
    {
        WithWindow(window =>
        {
            var cancel = Assert.Single(window.GetLogicalDescendants().OfType<Button>(), x => Equals(x.Content, "Cancel"));
            Assert.False(cancel.IsEnabled);
            Assert.DoesNotContain(window.GetLogicalDescendants().OfType<ProgressBar>(), x => x.IsVisible);
        });
    }

    private static void WithWindow(Action<MainWindow> action)
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        MainWindow? window = null;
        try { window = new MainWindow(Path.Combine(directory, "settings.json")); window.Show(); action(window); }
        finally { window?.Close(); Directory.Delete(directory, true); }
    }
}
