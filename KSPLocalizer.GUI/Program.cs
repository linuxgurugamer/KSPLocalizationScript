using Avalonia;
using System.Runtime.InteropServices;

namespace KSPLocalizer.GUI;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try { return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        catch (Exception ex)
        {
            string message = ex.ToString();
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KSPLocalizer");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "startup-error.log");
                File.AppendAllText(path, $"{DateTimeOffset.Now:O}\n{message}\n\n");
                message += "\n\nLog: " + path;
            }
            catch (Exception logError) { message += "\nCould not write startup log: " + logError.Message; }
            Console.Error.WriteLine(message);
            if (OperatingSystem.IsWindows())
            {
                try { MessageBoxW(IntPtr.Zero, message, "KSPLocalizer startup error", 0x10); }
                catch { /* Preserve original failure exit code. */ }
            }
            return 1;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
