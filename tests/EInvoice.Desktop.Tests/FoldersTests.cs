using System.IO;

namespace EInvoice.Desktop.Tests;

public sealed class FoldersTests : IDisposable
{
    private readonly string home = Directory.CreateTempSubdirectory("einvoice-test-").FullName;

    private string Old => Path.Combine(home, "Meine Rechnungen");
    private string New => Path.Combine(home, "Invoice", "My Invoices");

    public void Dispose() => Directory.Delete(home, recursive: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_former_default_folder_is_moved(bool isInSettings)
    {
        CreateInvoice(Old);

        Assert.Equal(New, Folders.MoveInvoices(isInSettings ? Old : "", New, [Old]));

        Assert.True(File.Exists(Path.Combine(New, "2026", "RE-1.pdf")));
        Assert.False(Directory.Exists(Old));
    }

    [Fact]
    public void A_folder_the_user_chose_stays()
    {
        var chosen = Path.Combine(home, "Büro");
        CreateInvoice(chosen);

        Assert.Equal(chosen, Folders.MoveInvoices(chosen, New, [Old]));
        Assert.True(File.Exists(Path.Combine(chosen, "2026", "RE-1.pdf")));
    }

    [Fact]
    public void New_users_start_with_the_new_folder() => Assert.Equal(New, Folders.MoveInvoices("", New, [Old]));

    [Fact]
    public void Existing_files_are_never_overwritten()
    {
        CreateInvoice(Old);
        CreateInvoice(New);

        Assert.Equal(Old, Folders.MoveInvoices(Old, New, [Old]));
        Assert.True(File.Exists(Path.Combine(Old, "2026", "RE-1.pdf")));
    }

    [Fact]
    public void The_old_folder_stays_in_use_while_a_file_is_open()
    {
        CreateInvoice(Old);

        using (File.OpenRead(Path.Combine(Old, "2026", "RE-1.pdf")))
            Assert.Equal(Old, Folders.MoveInvoices(Old, New, [Old]));

        Assert.True(File.Exists(Path.Combine(Old, "2026", "RE-1.pdf")));
    }

    private static void CreateInvoice(string folder)
    {
        Directory.CreateDirectory(Path.Combine(folder, "2026"));
        File.WriteAllText(Path.Combine(folder, "2026", "RE-1.pdf"), "");
    }
}
