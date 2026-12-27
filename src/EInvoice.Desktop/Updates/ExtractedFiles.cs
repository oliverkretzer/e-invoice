using System.IO;

namespace EInvoice.Desktop.Updates;

/// <summary>
/// The single EXE extracts about 150 MB to "%Temp%\.net\EInvoice\(version)" on its first start.
/// .NET never deletes these folders, so every update would leave one behind.
/// </summary>
public static class ExtractedFiles
{
    private const string DeletedSuffix = ".deleted";

    /// <summary>Newer folders are kept, because another version may be extracting its files right now.</summary>
    private static readonly TimeSpan MinimumAge = TimeSpan.FromDays(1);

    /// <param name="current">The folder with the files of the running version.</param>
    public static void DeleteOldVersions(string current)
    {
        var folder = new DirectoryInfo(Path.TrimEndingDirectorySeparator(current));
        if (folder.Parent is not { Name: "EInvoice", Parent.Name: ".net" } versions)
            return;
        foreach (var version in versions.GetDirectories())
        {
            if (version.Name.Equals(folder.Name, StringComparison.OrdinalIgnoreCase) || DateTime.UtcNow - version.LastWriteTimeUtc < MinimumAge)
                continue;
            try
            {
                // Windows refuses to rename the folder of a running app, so either everything is deleted or nothing
                if (!version.Name.EndsWith(DeletedSuffix, StringComparison.Ordinal))
                    version.MoveTo(version.FullName + DeletedSuffix);
                version.Delete(recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Still in use: the next start tries again
            }
        }
    }
}
