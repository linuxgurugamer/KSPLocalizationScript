namespace KspLocalizer;

public sealed record BackupFile(string Path, bool Created, bool BackupValid, bool CurrentMatches);
public sealed record BackupSession(string Id, string State, IReadOnlyList<BackupFile> Files)
{
    public override string ToString() => $"{Id} — {State} — {Files.Count} files";
}
