using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using KspLocalizer;

namespace KSPLocalizer.GUI;

public sealed partial class MainWindow
{
    private sealed class LiveWriter : StringWriter
    {
        private readonly object Sync = new();
        public override void Write(char value) { lock (Sync) base.Write(value); }
        public override void Write(string? value) { lock (Sync) base.Write(value); }
        public override void WriteLine(string? value) { lock (Sync) base.WriteLine(value); }
        public string Snapshot() { lock (Sync) return ToString(); }
    }
    private CancellationTokenSource? ActiveCancellation;
    private readonly Button CancelOperation = new() { Content = "Cancel", IsEnabled = false };
    private readonly ProgressBar Activity = new() { Width = 100, IsVisible = false, IsIndeterminate = true };
    private StackPanel BuildOperationFooter()
    {
        CancelOperation.Click += (_, _) => { ActiveCancellation?.Cancel(); CancelOperation.IsEnabled = false; Status.Text = "Cancellation requested; waiting for a safe checkpoint…"; };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Status, Activity, CancelOperation } };
    }
    private void SetOperationControls(bool enabled)
    {
        if (Content is DockPanel root)
            foreach (var child in root.Children)
                if (DockPanel.GetDock(child) != Dock.Bottom) child.IsEnabled = enabled;
        Activity.IsVisible = !enabled;
    }
    private async Task<(LocalizationResult Result, string Log)> ExecuteLive(string[] args, TextBox? log)
    {
        using var cancellation = new CancellationTokenSource();
        ActiveCancellation = cancellation; CancelOperation.IsEnabled = true;
        using var writer = new LiveWriter();
        var progress = new Progress<string>(message => { if (!cancellation.IsCancellationRequested && ActiveCancellation == cancellation) Status.Text = message; });
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        string Snapshot() => writer.Snapshot();
        timer.Tick += (_, _) => { if (log != null) log.Text = Snapshot(); };
        timer.Start();
        try
        {
            var result = await Task.Run(() => LocalizationEngine.Execute(args, writer, writer, capturePreview: true, cancellationToken: cancellation.Token, progress: progress));
            return (result, Snapshot());
        }
        finally { timer.Stop(); ActiveCancellation = null; CancelOperation.IsEnabled = false; }
    }
}
