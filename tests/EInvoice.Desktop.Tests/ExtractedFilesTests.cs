using System.IO;
using EInvoice.Desktop.Updates;

namespace EInvoice.Desktop.Tests;

public sealed class ExtractedFilesTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("einvoice-test-").FullName;

    public void Dispose() => Directory.Delete(temp, recursive: true);

    [Fact]
    public void Deletes_older_versions_but_not_the_current_or_a_new_one()
    {
        var current = Create(".net/EInvoice/current", daysOld: 30);
        var old = Create(".net/EInvoice/old", daysOld: 2);
        var recent = Create(".net/EInvoice/recent", daysOld: 0);
        var otherApp = Create(".net/Other/old", daysOld: 30);

        ExtractedFiles.DeleteOldVersions(current + Path.DirectorySeparatorChar);

        Assert.False(Directory.Exists(old));
        Assert.All([current, recent, otherApp], folder => Assert.True(File.Exists(Path.Combine(folder, "app.dll"))));
    }

    [Fact]
    public void Leaves_a_version_alone_that_is_still_running()
    {
        var current = Create(".net/EInvoice/current", daysOld: 0);
        var running = Create(".net/EInvoice/running", daysOld: 2);
        File.WriteAllText(Path.Combine(running, "other.dll"), "");
        Directory.SetLastWriteTimeUtc(running, DateTime.UtcNow.AddDays(-2));

        using (File.Open(Path.Combine(running, "app.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            ExtractedFiles.DeleteOldVersions(current);

        Assert.Equal(2, Directory.GetFiles(running).Length);
    }

    [Fact]
    public void Does_nothing_outside_the_extraction_folder()
    {
        var current = Create("Programs/EInvoice/current", daysOld: 0);
        var neighbor = Create("Programs/EInvoice/other", daysOld: 30);

        ExtractedFiles.DeleteOldVersions(current);

        Assert.True(Directory.Exists(neighbor));
    }

    private string Create(string name, int daysOld)
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp, name)).FullName;
        File.WriteAllText(Path.Combine(folder, "app.dll"), "");
        Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow.AddDays(-daysOld));
        return folder;
    }
}
