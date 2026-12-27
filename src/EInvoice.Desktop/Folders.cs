using System.IO;

namespace EInvoice.Desktop;

/// <summary>
/// The default folders for finished invoices and backups. They are deliberately not in "Documents":
/// there, the controlled folder access of Windows Defender blocks unknown apps.
/// </summary>
public static class Folders
{
    private static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Test data stays together, so that it never mixes with real invoices and backups.</summary>
    private static readonly string Root = Path.Combine(AppPaths.IsTestData ? AppPaths.DataDirectory : Profile, "Invoice");

    public static string Invoices { get; } = Path.Combine(Root, "My Invoices");
    public static string Backups { get; } = Path.Combine(Root, "Backup");

    /// <summary>The default folders up to version 1.4, depending on the language of Windows.</summary>
    public static IReadOnlyList<string> FormerInvoices { get; } =
        AppPaths.IsTestData ? [] : [Path.Combine(Profile, "Meine Rechnungen"), Path.Combine(Profile, "My Invoices")];

    /// <summary>Moves the invoices from a former default folder to the new one. A folder chosen by the user stays.</summary>
    /// <param name="saved">The folder in the settings, or "" if there is none.</param>
    /// <param name="target">The new default folder.</param>
    /// <param name="former">The former default folders.</param>
    /// <returns>The folder to use. This is still the former one if it cannot be moved, e.g. because a file is open.</returns>
    public static string MoveInvoices(string saved, string target, IReadOnlyList<string> former)
    {
        if (saved != "" && !former.Contains(saved, StringComparer.OrdinalIgnoreCase))
            return saved;
        if (saved == "" && Directory.Exists(target))
            return target;
        var source = saved != "" ? saved : former.FirstOrDefault(Directory.Exists);
        if (source == null || !Directory.Exists(source))
            return target;
        if (Directory.Exists(target))
            return source;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            Directory.Move(source, target);
            return target;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e);
            return source;
        }
    }
}
