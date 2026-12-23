namespace KspLocalizer;

public sealed record TranslationRow(string Key, string English, string Translation, string Context, string Status);
public sealed record TranslationRevision(string Key, string English, string Context, string Translation, DateTimeOffset ImportedAt);
internal static class TranslationSnapshot
{
    internal static TranslationRow[] Rows = [];
    internal static TranslationRevision[] History = [];
    internal static void Reset() { Rows = []; History = []; }
}
