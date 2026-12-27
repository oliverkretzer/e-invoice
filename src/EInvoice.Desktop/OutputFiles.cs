using System.Diagnostics;
using System.IO;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop;

/// <summary>Saves finished documents to the output folder, with one subfolder per year.</summary>
public static class OutputFiles
{
    /// <returns>The path of the saved file.</returns>
    public static string Save(ExportFile file, int year)
    {
        var directory = Path.Combine(App.Settings.OutputFolder, year.ToString());
        var path = Path.Combine(directory, file.Name);
        try
        {
            Directory.CreateDirectory(directory);
            // An identical file may stay open in another app
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(file.Data))
                File.WriteAllBytes(path, file.Data);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e);
            bool isInUse = e is IOException && File.Exists(path);
            throw new IOException(isInUse ? Strings.FileInUse.With(file.Name) : Strings.FolderNotWritable.With(App.Settings.OutputFolder), e);
        }
    }

    public static void ShowInFolder(string path) => Process.Start("explorer.exe", $"/select,\"{path}\"");

    public static void Open(string pathOrUrl) => Process.Start(new ProcessStartInfo(pathOrUrl) { UseShellExecute = true });
}
