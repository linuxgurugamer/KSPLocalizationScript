namespace KspLocalizer;

// Used only inside the serialized engine operation.
internal static class OperationProgress
{
    private static CancellationToken Token;
    private static IProgress<string>? Progress;
    internal static void Begin(CancellationToken token, IProgress<string>? progress) { Token = token; Progress = progress; }
    internal static void End() { Token = default; Progress = null; }
    internal static void Check(string message) { Token.ThrowIfCancellationRequested(); Progress?.Report(message); Token.ThrowIfCancellationRequested(); }
    internal static void CommitBoundary() => Check("Final cancellation checkpoint; transaction will finish without interruption.");
}
