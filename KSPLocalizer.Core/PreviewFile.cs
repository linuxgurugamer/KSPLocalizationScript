using System.Text;
namespace KspLocalizer;

public sealed record PreviewFile(string Path, bool Created, string Before, string After, string? UnifiedDiff, string? DiffError)
{
    internal static PreviewFile Create(string root, ModificationPreview.FileChange change)
    {
        static string Decode(byte[]? bytes)
        {
            if (bytes == null) return "";
            using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true);
            return reader.ReadToEnd();
        }
        string? patch = null, error = null;
        try { patch = ModificationPreview.Unified(root, change); }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException) { error = ex.Message; }
        return new(change.Path, change.Before == null, Decode(change.Before), Decode(change.After), patch, error);
    }
}
