namespace KspLocalizer;

internal static class Program
{
    private static int Main(string[] args) => CommandLineInterface.Invoke(args,
        canonical => LocalizationEngine.Execute(canonical, Console.Out, Console.Error).ExitCode);
}
